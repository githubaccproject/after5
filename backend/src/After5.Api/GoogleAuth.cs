using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using After5.Application;
using After5.Domain;
using After5.Infrastructure;
using Google.Apis.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace After5.Api;

public record GoogleLogin([property: Required, StringLength(12000)] string Credential, Role Role);
public record NativeGoogleChallengeInput([property: Required, RegularExpression("^[A-F0-9]{64}$")] string CodeChallenge);
public record NativeGoogleLogin([property: Required, StringLength(12000)] string Credential, Role Role, Guid ChallengeId,
    [property: Required, RegularExpression("^[A-Za-z0-9_-]{43}$")] string CodeVerifier);
public record GoogleIdentity(string Subject, string Email, string Name, string Nonce, bool Authoritative = false);
public interface IGoogleTokenValidator { Task<GoogleIdentity> ValidateAsync(string credential, string clientId); }

public sealed class GoogleTokenValidator : IGoogleTokenValidator
{
    public async Task<GoogleIdentity> ValidateAsync(string credential, string clientId)
    {
        // Google's library checks signature, issuer, expiry and our exact audience.
        var payload = await GoogleJsonWebSignature.ValidateAsync(credential,
            new GoogleJsonWebSignature.ValidationSettings { Audience = new[] { clientId } });
        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Subject) || string.IsNullOrWhiteSpace(payload.Email))
            throw new InvalidJwtException("A verified Google account is required.");
        using var json = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(credential.Split('.')[1]));
        var nonce = json.RootElement.TryGetProperty("nonce", out var n) ? n.GetString() ?? "" : "";
        return new(payload.Subject, payload.Email, payload.Name ?? "Learner", nonce, payload.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(payload.HostedDomain));
    }
}

public static class GoogleAuth
{
    public static void MapGoogleAuth(this WebApplication app, IConfiguration config, bool dev)
    {
        const string cookie = "after5-google-nonce";
        app.MapGet("/api/auth/google/challenge", (HttpContext ctx) =>
        {
            if (string.IsNullOrWhiteSpace(config["Google:ClientId"]))
                return Results.Problem(statusCode: 503, detail: "Google sign-in is awaiting configuration.");
            var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            ctx.Response.Cookies.Append(cookie, nonce, new CookieOptions {
                HttpOnly = true, Secure = !dev, SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromMinutes(5), Path = "/api/auth/google" });
            return Results.Ok(new { nonce });
        }).RequireRateLimiting("otp");

        async Task<IResult> SignIn(GoogleLogin input, HttpContext ctx,
            IGoogleTokenValidator validator, After5DbContext db, CancellationToken ct)
        {
            InputValidation.Validate(input);
            var adminLogin = ctx.Request.Path == "/api/auth/google/admin";
            if (adminLogin ? input.Role != Role.Admin : input.Role is not (Role.Parent or Role.Tutor))
                throw new DomainException("Administrator access is provisioned separately.", 403);
            var clientId = config["Google:ClientId"];
            if (string.IsNullOrWhiteSpace(clientId))
                throw new DomainException("Google sign-in is awaiting configuration.", 503);
            var nonce = ctx.Request.Cookies[cookie];
            if (string.IsNullOrEmpty(nonce)) throw new DomainException("Restart Google sign-in.", 401);
            GoogleIdentity identity;
            try { identity = await validator.ValidateAsync(input.Credential, clientId); }
            catch (InvalidJwtException) { throw new DomainException("Google sign-in could not be verified.", 401); }
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(nonce), Encoding.UTF8.GetBytes(identity.Nonce)))
                throw new DomainException("Restart Google sign-in.", 401);
            var user = await ResolveUser(identity, input.Role, adminLogin, config, db, ct);
            ctx.Response.Cookies.Delete(cookie, new CookieOptions { Path = "/api/auth/google", Secure = !dev, SameSite = SameSiteMode.Strict });
            return AuthTokens.Issue(user, config);
        }
        app.MapPost("/api/auth/google/native/challenge", async (NativeGoogleChallengeInput input, After5DbContext db, CancellationToken ct) =>
        {
            InputValidation.Validate(input);
            if (string.IsNullOrWhiteSpace(config["Google:ClientId"]))
                throw new DomainException("Google sign-in is awaiting configuration.", 503);
            var now = DateTimeOffset.UtcNow;
            await db.NativeGoogleChallenges.Where(c => c.ExpiresAt <= now).ExecuteDeleteAsync(ct);
            var challenge = new NativeGoogleChallenge { CodeChallenge = input.CodeChallenge,
                Nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), ExpiresAt = now.AddMinutes(5) };
            db.NativeGoogleChallenges.Add(challenge);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { challengeId = challenge.Id, challenge.Nonce });
        }).RequireRateLimiting("otp");

        async Task<IResult> NativeSignIn(NativeGoogleLogin input, HttpContext ctx,
            IGoogleTokenValidator validator, After5DbContext db, CancellationToken ct)
        {
            InputValidation.Validate(input);
            var adminLogin = ctx.Request.Path == "/api/auth/google/native/admin";
            if (adminLogin ? input.Role != Role.Admin : input.Role is not (Role.Parent or Role.Tutor))
                throw new DomainException("Administrator access is provisioned separately.", 403);
            var clientId = config["Google:ClientId"];
            if (string.IsNullOrWhiteSpace(clientId)) throw new DomainException("Google sign-in is awaiting configuration.", 503);
            var now = DateTimeOffset.UtcNow;
            var challenge = await db.NativeGoogleChallenges.AsNoTracking().SingleOrDefaultAsync(c => c.Id == input.ChallengeId, ct);
            var proof = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(input.CodeVerifier)));
            if (challenge == null || challenge.ExpiresAt <= now || !EqualsSecure(challenge.CodeChallenge, proof))
                throw new DomainException("Restart Google sign-in.", 401);
            GoogleIdentity identity;
            try { identity = await validator.ValidateAsync(input.Credential, clientId); }
            catch (InvalidJwtException) { throw new DomainException("Google sign-in could not be verified.", 401); }
            if (!EqualsSecure(challenge.Nonce, identity.Nonce)) throw new DomainException("Restart Google sign-in.", 401);
            // Atomic consumption prevents token replay even across multiple API instances.
            var consumedAt = DateTimeOffset.UtcNow;
            if (await db.NativeGoogleChallenges.Where(c => c.Id == input.ChallengeId && c.ExpiresAt > consumedAt).ExecuteDeleteAsync(ct) != 1)
                throw new DomainException("Restart Google sign-in.", 401);
            var user = await ResolveUser(identity, input.Role, adminLogin, config, db, ct);
            return AuthTokens.Issue(user, config);
        }
        app.MapPost("/api/auth/google/native", NativeSignIn).RequireRateLimiting("otp");
        app.MapPost("/api/auth/google/native/admin", NativeSignIn).RequireRateLimiting("otp");
        app.MapPost("/api/auth/google", SignIn).RequireRateLimiting("otp");
        app.MapPost("/api/auth/google/admin", SignIn).RequireRateLimiting("otp");
    }
    private static bool EqualsSecure(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
    private static async Task<User> ResolveUser(GoogleIdentity identity, Role role, bool adminLogin,
        IConfiguration config, After5DbContext db, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.GoogleSubject == identity.Subject, ct);
        if (adminLogin)
        {
            var allowed = config["Admin:GoogleEmail"];
            if (!identity.Authoritative || string.IsNullOrWhiteSpace(allowed) || !string.Equals(identity.Email, allowed.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new DomainException("This Google account is not authorised as an administrator.", 403);
            if (user != null) { user.Email = identity.Email; if (user.Role != Role.Admin) { user.Role = Role.Admin; user.AuthVersion++; } }
        }
        if (!adminLogin && user?.Role == Role.Admin) throw new DomainException("Use administrator sign-in.", 403);
        if (user?.IsSuspended == true) throw new DomainException("This account is suspended. Contact support.", 403);
        if (user != null && user.Role != role)
            throw new DomainException("Choose the role associated with your account.", 403);
        if (user == null)
        {
            // Never auto-link an existing phone account by email.
            user = new User { GoogleSubject = identity.Subject, Email = identity.Email,
                Name = identity.Name[..Math.Min(identity.Name.Length, 100)], Role = role };
            db.Users.Add(user);
        }
        if (adminLogin) db.AuditEvents.Add(new AuditEvent { ActorId = user.Id, EntityId = user.Id, Action = "AdminGoogleSignIn" });
        await db.SaveChangesAsync(ct);
        return user;
    }

}
