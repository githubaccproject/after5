using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using After5.Application;
using After5.Domain;
using After5.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace After5.Api;

public record ReviewLogin([property: Required, StringLength(100)] string Username,
    [property: Required, StringLength(200)] string Password, Role Role);
public record ReviewAccount(string Username, string Role, string PasswordHash);

// Dedicated, revocable accounts for store review. Never creates an administrator or links a real Google account.
public static class ReviewAccess
{
    public static bool Enabled(IConfiguration config) => config.GetValue<bool>("Review:Enabled");
    public static ReviewAccount[] Accounts(IConfiguration config)
    {
        var json = config["Review:Accounts"];
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<ReviewAccount[]>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []; }
        catch (JsonException) { throw new InvalidOperationException("Invalid review account configuration."); }
    }
    private static string Normalize(string username) => username.Trim().ToUpperInvariant();
    public static bool IsCurrent(ReviewCredential credential, IConfiguration config, Role role) => Enabled(config) &&
        Accounts(config).Any(a => Normalize(a.Username) == credential.Username && a.PasswordHash == credential.PasswordHash && a.Role == role.ToString());

    public static async Task ProvisionAsync(After5DbContext db, IConfiguration config, CancellationToken ct = default)
    {
        if (!Enabled(config)) return;
        var accounts = Accounts(config);
        if (accounts.Length is < 1 or > 2 || accounts.Select(a => Normalize(a.Username)).Distinct().Count() != accounts.Length)
            throw new InvalidOperationException("Configure one or two unique review accounts.");
        foreach (var account in accounts)
        {
            var username = Normalize(account.Username);
            if (!System.Text.RegularExpressions.Regex.IsMatch(username, "^[A-Z0-9._@-]{3,100}$") ||
                !Enum.TryParse<Role>(account.Role, out var role) || role is not (Role.Parent or Role.Tutor) || !ReviewPasswords.ValidHash(account.PasswordHash))
                throw new InvalidOperationException("Review accounts require a valid username, learner/tutor role and PBKDF2 password hash.");
            var credential = await db.ReviewCredentials.SingleOrDefaultAsync(c => c.Username == username, ct);
            if (credential == null)
            {
                var user = new User { Name = role == Role.Parent ? "Review Learner" : "Review Tutor", Role = role };
                db.Users.Add(user);
                db.ReviewCredentials.Add(new() { UserId = user.Id, Username = username, PasswordHash = account.PasswordHash });
            }
            else
            {
                var user = await db.Users.SingleAsync(u => u.Id == credential.UserId, ct);
                if (user.Role != role || user.GoogleSubject != null || user.Phone != null || user.Email != null)
                    throw new InvalidOperationException("Review accounts cannot change role or replace an existing account.");
                if (credential.PasswordHash != account.PasswordHash) { credential.PasswordHash = account.PasswordHash; user.AuthVersion++; }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    public static void MapReviewAccess(this WebApplication app, IConfiguration config)
    {
        app.MapPost("/api/auth/review", async (ReviewLogin input, After5DbContext db, CancellationToken ct) =>
        {
            if (!Enabled(config)) return Results.NotFound();
            InputValidation.Validate(input);
            if (input.Role is not (Role.Parent or Role.Tutor)) throw new DomainException("Administrator access is provisioned separately.", 403);
            var username = Normalize(input.Username);
            var credential = await db.ReviewCredentials.AsNoTracking().SingleOrDefaultAsync(c => c.Username == username, ct);
            // Same PBKDF2 work for unknown accounts; error does not disclose which field was wrong.
            var valid = ReviewPasswords.Verify(input.Password, credential?.PasswordHash ?? ReviewPasswords.DummyHash);
            var user = credential == null ? null : await db.Users.SingleAsync(u => u.Id == credential.UserId, ct);
            if (!valid || credential == null || user == null || !IsCurrent(credential, config, user.Role) || user.IsSuspended || user.Role != input.Role)
                throw new DomainException("Check your account details and selected role.", 401);
            db.AuditEvents.Add(new AuditEvent { ActorId = user.Id, EntityId = user.Id, Action = "ReviewAccountSignIn" });
            await db.SaveChangesAsync(ct);
            return AuthTokens.Issue(user, config);
        }).RequireRateLimiting("otp");
    }
}

public static class ReviewPasswords
{
    // This is a non-secret dummy verifier, never an account password.
    internal static readonly string DummyHash = $"pbkdf2-sha256:600000:{Convert.ToBase64String(new byte[16])}:{Convert.ToBase64String(new byte[32])}";
    public static bool ValidHash(string? hash) => TryParse(hash, out _, out _, out _);
    public static bool Verify(string password, string hash)
    {
        if (!TryParse(hash, out var iterations, out var salt, out var expected)) return false;
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
    private static bool TryParse(string? hash, out int iterations, out byte[] salt, out byte[] expected)
    {
        iterations = 0; salt = []; expected = [];
        if (hash == null || hash.Length > 256) return false;
        var parts = hash.Split(':');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" || !int.TryParse(parts[1], out iterations) || iterations is < 600000 or > 1000000) return false;
        try { salt = Convert.FromBase64String(parts[2]); expected = Convert.FromBase64String(parts[3]); }
        catch (FormatException) { return false; }
        return salt.Length == 16 && expected.Length == 32;
    }
}
