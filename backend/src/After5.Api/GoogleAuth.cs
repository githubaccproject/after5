using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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
            if (user != null && user.Role != input.Role)
                throw new DomainException("Choose the role associated with your account.", 403);
            if (user == null)
            {
                // Never auto-link an existing phone account by email.
                user = new User { GoogleSubject = identity.Subject, Email = identity.Email,
                    Name = identity.Name[..Math.Min(identity.Name.Length, 100)], Role = input.Role };
                db.Users.Add(user);
            }
            if (adminLogin) db.AuditEvents.Add(new AuditEvent { ActorId = user.Id, EntityId = user.Id, Action = "AdminGoogleSignIn" });
            await db.SaveChangesAsync(ct);
            ctx.Response.Cookies.Delete(cookie, new CookieOptions { Path = "/api/auth/google", Secure = !dev, SameSite = SameSiteMode.Strict });
            var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"],
                [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()),
                 new Claim("auth_version", user.AuthVersion.ToString()), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())],
                expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256));
            return Results.Ok(new { user = new { user.Id, user.Name, phone = user.Phone ?? "", user.Email, role = user.Role.ToString() },
                accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresIn = 900 });
        }
        app.MapPost("/api/auth/google", SignIn).RequireRateLimiting("otp");
        app.MapPost("/api/auth/google/admin", SignIn).RequireRateLimiting("otp");
    }
}
