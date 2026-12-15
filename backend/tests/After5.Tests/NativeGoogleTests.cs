using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using After5.Domain;
using After5.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace After5.Tests;
public class NativeGoogleTests
{
    private const string Verifier = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private static async Task<JsonElement> Challenge(HttpClient c) => await (await c.PostAsJsonAsync("/api/auth/google/native/challenge",
        new { codeChallenge = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))) })).Content.ReadFromJsonAsync<JsonElement>();
    private static object Login(JsonElement challenge, string role = "Parent", string? nonce = null, string verifier = Verifier, string subject = "native-one") =>
        new { credential = subject + "|" + (nonce ?? challenge.GetProperty("nonce").GetString()), role, challengeId = challenge.GetProperty("challengeId").GetString(), codeVerifier = verifier };

    [Fact] public async Task NativeSignInWorksWithoutCookiesAndCannotReplay()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(new() { HandleCookies = false });
        var challenge = await Challenge(c); var input = Login(challenge);
        var result = await c.PostAsJsonAsync("/api/auth/google/native", input); result.EnsureSuccessStatusCode();
        var session = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Parent", session.GetProperty("user").GetProperty("role").GetString());
        c.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/admin/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/google/native", input)).StatusCode);
    }
    [Fact] public async Task ProofAndTokenNonceMustBothMatch()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); var challenge = await Challenge(c);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge, verifier: new string('B',43)))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge, nonce: "wrong"))).StatusCode);
        (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge))).EnsureSuccessStatusCode();
    }
    [Fact] public async Task ExpiredChallengesAndForgedTokensAreRejected()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); var challenge = await Challenge(c);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/google/native", new { credential = "invalid", role = "Parent", challengeId = challenge.GetProperty("challengeId").GetString(), codeVerifier = Verifier })).StatusCode);
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<After5DbContext>();
        var stored = await db.NativeGoogleChallenges.SingleAsync(); stored.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge))).StatusCode);
    }
    [Fact] public async Task NativeCannotEscalateRoleAndAdminRequiresOwner()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); var challenge = await Challenge(c);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge, "Admin"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/google/native/admin", Login(challenge, "Admin"))).StatusCode);
        challenge = await Challenge(c);
        (await c.PostAsJsonAsync("/api/auth/google/native/admin", Login(challenge, "Admin", subject: "owner"))).EnsureSuccessStatusCode();
        challenge = await Challenge(c);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/google/native", Login(challenge, "Tutor", subject: "owner"))).StatusCode);
    }
}
