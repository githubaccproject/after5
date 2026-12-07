using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
namespace After5.Tests;
public class AdminTests
{
    private static async Task<HttpClient> Google(GoogleTestApp app,string sub,string role,string endpoint="/api/auth/google")
    {
        var c=app.CreateClient();var nonce=(await c.GetFromJsonAsync<JsonElement>("/api/auth/google/challenge")).GetProperty("nonce").GetString();
        var r=await c.PostAsJsonAsync(endpoint,new{credential=sub+"|"+nonce,role});r.EnsureSuccessStatusCode();
        var token=(await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();c.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);return c;
    }
    [Fact] public async Task OnlyConfiguredGoogleOwnerCanEnterAdmin()
    {
        using var app=new GoogleTestApp();using var c=app.CreateClient();var nonce=(await c.GetFromJsonAsync<JsonElement>("/api/auth/google/challenge")).GetProperty("nonce").GetString();
        Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/auth/google/admin",new{credential="intruder|"+nonce,role="Admin"})).StatusCode);
        using var owner=await Google(app,"owner","Admin","/api/auth/google/admin");(await owner.GetAsync("/api/admin/overview")).EnsureSuccessStatusCode();
        foreach(var path in new[]{"users","requests","settings","activity"}) (await owner.GetAsync("/api/admin/"+path)).EnsureSuccessStatusCode();
        using var learner=await Google(app,"learner","Parent");
        foreach(var path in new[]{"overview","users","requests","settings","activity"}) Assert.Equal(HttpStatusCode.Forbidden,(await learner.GetAsync("/api/admin/"+path)).StatusCode);
    }
    [Fact] public async Task SuspensionRevokesExistingTokensAndReactivationNeedsFreshLogin()
    {
        using var app=new GoogleTestApp();using var owner=await Google(app,"owner","Admin","/api/auth/google/admin");using var learner=await Google(app,"student","Parent");
        var me=await learner.GetFromJsonAsync<JsonElement>("/api/me");var id=me.GetProperty("id").GetString();
        var url=$"/api/admin/users/{id}/status";
        Assert.Equal(HttpStatusCode.BadRequest,(await owner.PatchAsJsonAsync(url,new{suspended=true,reason="",version=0})).StatusCode);
        (await owner.PatchAsJsonAsync(url,new{suspended=true,reason="Pilot account review",version=0})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized,(await learner.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await owner.PatchAsJsonAsync(url,new{suspended=false,reason="Review complete",version=0})).StatusCode);
        (await owner.PatchAsJsonAsync(url,new{suspended=false,reason="Review complete",version=1})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized,(await learner.GetAsync("/api/me")).StatusCode);
        using var fresh=await Google(app,"student","Parent");(await fresh.GetAsync("/api/me")).EnsureSuccessStatusCode();
        var activity=await owner.GetFromJsonAsync<JsonElement>("/api/admin/activity");Assert.Contains(activity.GetProperty("items").EnumerateArray(),a=>a.GetProperty("action").GetString()=="AccountSuspended");
    }
    [Fact] public async Task OwnerCannotSuspendAdminAndSettingsAreVersionedAndApplied()
    {
        using var app=new GoogleTestApp();using var owner=await Google(app,"owner","Admin","/api/auth/google/admin");
        var me=await owner.GetFromJsonAsync<JsonElement>("/api/me");
        Assert.Equal(HttpStatusCode.Forbidden,(await owner.PatchAsJsonAsync($"/api/admin/users/{me.GetProperty("id").GetString()}/status",new{suspended=true,reason="Wrong target",version=0})).StatusCode);
        var payload=new{subjects=new[]{"Mathematics"},localities=new[]{"Kondapur"},version=0};
        (await owner.PutAsJsonAsync("/api/admin/settings",payload)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await owner.PutAsJsonAsync("/api/admin/settings",payload)).StatusCode);
        var config=await owner.GetFromJsonAsync<JsonElement>("/api/config");Assert.Single(config.GetProperty("subjects").EnumerateArray());
        using var learner=await Google(app,"learner","Parent");
        Assert.Equal(HttpStatusCode.BadRequest,(await learner.PostAsJsonAsync("/api/children",new{name="Example",grade="3",board="CBSE",subject="Science",locality="Kondapur",address="Fictional test address"})).StatusCode);
    }
    [Fact] public async Task OwnerPromotionInvalidatesPriorLearnerToken()
    {
        using var app=new GoogleTestApp();using var learner=await Google(app,"owner","Parent");using var admin=await Google(app,"owner","Admin","/api/auth/google/admin");
        Assert.Equal(HttpStatusCode.Unauthorized,(await learner.GetAsync("/api/me")).StatusCode);(await admin.GetAsync("/api/admin/overview")).EnsureSuccessStatusCode();
    }
}
