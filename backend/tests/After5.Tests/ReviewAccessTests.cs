using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using After5.Api;
using After5.Domain;
using After5.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace After5.Tests;
public class ReviewAccessTests
{
    // Fictional test fixture, never provisioned in a deployment.
    private const string Password = "Fictional-test-password-only-123";
    private static string Hash(string password) { var salt = RandomNumberGenerator.GetBytes(16); return $"pbkdf2-sha256:600000:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32))}"; }
    private static readonly string PasswordHash = Hash(Password);
    private static async Task Configure(GoogleTestApp app, string? hash = null)
    {
        var config = app.Services.GetRequiredService<IConfiguration>(); config["Review:Enabled"] = "true";
        config["Review:Accounts"] = JsonSerializer.Serialize(new[] { new ReviewAccount("review.learner", "Parent", hash ?? PasswordHash), new ReviewAccount("review.tutor", "Tutor", PasswordHash) });
        using var scope = app.Services.CreateScope(); await ReviewAccess.ProvisionAsync(scope.ServiceProvider.GetRequiredService<After5DbContext>(), config);
    }
    private static async Task<HttpResponseMessage> Login(HttpClient c, string role = "Parent", string password = Password) => await c.PostAsJsonAsync("/api/auth/review", new { username = role == "Tutor" ? "review.tutor" : "review.learner", password, role });

    [Fact] public async Task DisabledByDefaultAndNoAdminOrWrongRoleAccess()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await Login(c)).StatusCode);
        await Configure(app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(c, password: "incorrect")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Login(c, "Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/review", new { username = "review.learner", password = Password, role = "Tutor" })).StatusCode);
        foreach (var role in new[] { "Parent", "Tutor" })
        {
            var result = await Login(c, role); result.EnsureSuccessStatusCode(); var body = await result.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(role, body.GetProperty("user").GetProperty("role").GetString());
            c.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("accessToken").GetString());
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/admin/overview")).StatusCode);
        }
    }
    [Fact] public async Task RotationRemovalSuspensionAndDisableRevokeExistingSessions()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); await Configure(app);
        async Task SignIn() { var result = await Login(c); result.EnsureSuccessStatusCode(); var body = await result.Content.ReadFromJsonAsync<JsonElement>(); c.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("accessToken").GetString()); }
        await SignIn();
        var config = app.Services.GetRequiredService<IConfiguration>(); config["Review:Enabled"] = "false";
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/me")).StatusCode);
        config["Review:Enabled"] = "true";
        await Configure(app, Hash(Password));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/me")).StatusCode);
        await SignIn(); config["Review:Accounts"] = "[]";
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/me")).StatusCode);
        await Configure(app); await SignIn();
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<After5DbContext>();
        var credential = await db.ReviewCredentials.SingleAsync(x => x.Username == "REVIEW.LEARNER"); var user = await db.Users.SingleAsync(x => x.Id == credential.UserId);
        Assert.Null(user.GoogleSubject); Assert.Null(user.Phone); Assert.Null(user.Email);
        user.IsSuspended = true; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(c)).StatusCode);
    }
    [Fact] public async Task ProvisioningCannotCreateAdminOrChangeRolesAndRejectsWeakHashes()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); await Configure(app);
        var config = app.Services.GetRequiredService<IConfiguration>();
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<After5DbContext>();
        foreach (var account in new[] { new ReviewAccount("review.learner", "Admin", PasswordHash), new ReviewAccount("review.learner", "Tutor", PasswordHash), new ReviewAccount("review.learner", "Parent", "plaintext") })
        {
            config["Review:Accounts"] = JsonSerializer.Serialize(new[] { account });
            await Assert.ThrowsAsync<InvalidOperationException>(() => ReviewAccess.ProvisionAsync(db, config));
        }
        Assert.False(ReviewPasswords.ValidHash("pbkdf2-sha256:1:AAAA:AAAA"));
        Assert.False(ReviewPasswords.Verify("incorrect", PasswordHash));
    }
}
