using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using After5.Api;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace After5.Tests;

public sealed class GoogleTestApp : WebApplicationFactory<Program>
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"after5-google-{Guid.NewGuid()}.db");
    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");
        b.UseSetting("ConnectionStrings:Database", $"Data Source={path}");
        b.UseSetting("Google:ClientId", "test.apps.googleusercontent.com");
        b.UseSetting("Admin:GoogleEmail", "owner@gmail.com");
        b.ConfigureServices(s => { s.RemoveAll<IGoogleTokenValidator>(); s.AddSingleton<IGoogleTokenValidator, FakeGoogleValidator>(); });
    }
    protected override void Dispose(bool disposing) { base.Dispose(disposing); foreach (var p in new[] {path, path+"-wal",path+"-shm"}) if (File.Exists(p)) File.Delete(p); }
}
public sealed class FakeGoogleValidator : IGoogleTokenValidator
{
    public Task<GoogleIdentity> ValidateAsync(string credential, string clientId)
    {
        if (credential == "invalid") throw new InvalidJwtException("Invalid signature");
        var pieces = credential.Split('|');
        return Task.FromResult(new GoogleIdentity(pieces[0], pieces[0] == "owner" ? "owner@gmail.com" : "test@example.com", "Test Learner", pieces[1], true));
    }
}
public class GoogleAuthTests
{
    private static async Task<string> Challenge(HttpClient c) => (await c.GetFromJsonAsync<JsonElement>("/api/auth/google/challenge")).GetProperty("nonce").GetString()!;
    [Fact] public async Task RealValidatorRejectsForgedCredential() { await Assert.ThrowsAsync<InvalidJwtException>(() => new GoogleTokenValidator().ValidateAsync("forged", "test.apps.googleusercontent.com")); }
    [Fact] public async Task GoogleIdentityCreatesLearnerWithoutPhoneAndUsesStableSubject()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient();
        var nonce = await Challenge(c);
        var r = await c.PostAsJsonAsync("/api/auth/google", new {credential="subject-one|"+nonce, role="Parent"});
        r.EnsureSuccessStatusCode(); var first = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("", first.GetProperty("user").GetProperty("phone").GetString());
        nonce = await Challenge(c);
        r = await c.PostAsJsonAsync("/api/auth/google", new {credential="subject-one|"+nonce, role="Parent"});
        r.EnsureSuccessStatusCode(); var second = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(first.GetProperty("user").GetProperty("id").GetString(), second.GetProperty("user").GetProperty("id").GetString());
    }
    [Fact] public async Task GoogleRejectsAdminRoleAndRoleEscalation()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient(); var nonce = await Challenge(c);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/google",new {credential="one|"+nonce,role="Admin"})).StatusCode);
        (await c.PostAsJsonAsync("/api/auth/google", new {credential="one|"+nonce,role="Parent"})).EnsureSuccessStatusCode();
        nonce = await Challenge(c);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/google",new {credential="one|"+nonce,role="Tutor"})).StatusCode);
    }
    [Fact] public async Task GoogleRejectsMissingChallengeWrongNonceAndInvalidToken()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.PostAsJsonAsync("/api/auth/google",new {credential="one|wrong",role="Tutor"})).StatusCode);
        await Challenge(c);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.PostAsJsonAsync("/api/auth/google",new {credential="one|wrong",role="Tutor"})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.PostAsJsonAsync("/api/auth/google",new {credential="invalid",role="Tutor"})).StatusCode);
    }
    [Fact] public async Task MultipleGoogleUsersWithoutPhonesCanRegister()
    {
        using var app = new GoogleTestApp(); using var c = app.CreateClient();
        foreach (var sub in new[] {"one","two"}) { var nonce=await Challenge(c); (await c.PostAsJsonAsync("/api/auth/google",new {credential=sub+"|"+nonce,role="Tutor"})).EnsureSuccessStatusCode(); }
    }
}
