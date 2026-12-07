using System.Security.Cryptography;
using System.Text;
using System.Net.Http.Json;
using System.Text.Json;
using After5.Application;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
namespace After5.Infrastructure;

public sealed class Msg91SmsSender(HttpClient client, IConfiguration config) : ISmsSender
{
    public async Task SendOtpAsync(string phone, string code, CancellationToken ct)
    {
        var auth = config["Sms:AuthKey"] ?? throw new InvalidOperationException("Configure the SMS provider key.");
        var template = config["Sms:TemplateId"] ?? throw new InvalidOperationException("Configure an approved SMS template.");
        if (string.IsNullOrWhiteSpace(auth) || string.IsNullOrWhiteSpace(template)) throw new InvalidOperationException("Mobile login is awaiting SMS configuration.");
        var variable = config["Sms:OtpVariable"] ?? "VAR1";
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://control.msg91.com/api/v5/flow"); request.Headers.Add("authkey", auth); request.Headers.Add("accept", "application/json");
        request.Content = JsonContent.Create(new { template_id = template, short_url = "0", recipients = new[] { new Dictionary<string, string> { { "mobiles", phone.TrimStart('+') }, { variable, code } } } });
        using var response = await client.SendAsync(request, ct); response.EnsureSuccessStatusCode(); using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (!body.RootElement.TryGetProperty("type", out var type) || type.GetString() != "success") throw new InvalidOperationException("The SMS provider did not accept the message.");
    }
}
public sealed class LocalSmsSender(IHostEnvironment env) : ISmsSender
{
    public Task SendOtpAsync(string phone, string code, CancellationToken ct) { if (!env.IsDevelopment()) throw new InvalidOperationException("Development SMS is unavailable in production."); return Task.CompletedTask; }
}
public sealed class SecretProtector(IConfiguration config) : ISecretProtector
{
    public string Protect(string value) { if (string.IsNullOrEmpty(value)) return ""; var key = Convert.FromBase64String(config["Security:DocumentKey"] ?? throw new InvalidOperationException("Document encryption key is missing.")); var nonce = RandomNumberGenerator.GetBytes(12); var plain = Encoding.UTF8.GetBytes(value); var cipher = new byte[plain.Length]; var tag = new byte[16]; using var aes = new AesGcm(key, 16); aes.Encrypt(nonce, plain, cipher, tag); return Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray()); }
}
public sealed class AzureDocumentStore(IConfiguration config) : IDocumentStore
{
    private BlobServiceClient Client() => new(new Uri(config["Storage:Endpoint"] ?? throw new InvalidOperationException("Storage endpoint is missing.")), new DefaultAzureCredential());
    private string Container => config["Storage:Container"] ?? "tutor-documents";
    public async Task SaveAsync(string blobName, Stream stream, string contentType, CancellationToken ct) { var blob = Client().GetBlobContainerClient(Container).GetBlobClient(blobName); await blob.UploadAsync(stream, new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType, ContentDisposition = "attachment" }, Conditions = new Azure.Storage.Blobs.Models.BlobRequestConditions { IfNoneMatch = Azure.ETag.All } }, ct); }
    public async Task DeleteAsync(string blobName, CancellationToken ct) => await Client().GetBlobContainerClient(Container).GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: ct);
    public async Task<string> ReadUrlAsync(string blobName, CancellationToken ct) { var client = Client(); var now = DateTimeOffset.UtcNow; var key = await client.GetUserDelegationKeyAsync(now.AddMinutes(-1), now.AddMinutes(5), ct); var sas = new BlobSasBuilder { BlobContainerName = Container, BlobName = blobName, Resource = "b", StartsOn = now.AddMinutes(-1), ExpiresOn = now.AddMinutes(5), Protocol = SasProtocol.Https, ContentDisposition = "attachment" }; sas.SetPermissions(BlobSasPermissions.Read); return new BlobUriBuilder(client.GetBlobContainerClient(Container).GetBlobClient(blobName).Uri) { Sas = sas.ToSasQueryParameters(key, client.AccountName) }.ToUri().ToString(); }
}
public sealed class LocalDocumentStore(IHostEnvironment env) : IDocumentStore
{
    private string Root => Path.Combine(env.ContentRootPath, "App_Data", "documents");
    public async Task SaveAsync(string blobName, Stream stream, string contentType, CancellationToken ct) { Directory.CreateDirectory(Root); await using var file = new FileStream(Path.Combine(Root, Path.GetFileName(blobName)), FileMode.CreateNew); await stream.CopyToAsync(file, ct); }
    public Task DeleteAsync(string blobName, CancellationToken ct) { File.Delete(Path.Combine(Root, Path.GetFileName(blobName))); return Task.CompletedTask; }
    public Task<string> ReadUrlAsync(string blobName, CancellationToken ct) => throw new After5.Domain.DomainException("Local document downloads are disabled. Use private Azure Blob Storage for review links.", 503);
}
public sealed class ServiceBusPublisher(IConfiguration config) : IEventPublisher, IAsyncDisposable
{
    private readonly ServiceBusClient client = new(config["ServiceBus:Namespace"] ?? throw new InvalidOperationException("Service Bus namespace is missing."), new DefaultAzureCredential());
    public async Task PublishAsync(Guid id, string kind, string payload, CancellationToken ct) { await using var sender = client.CreateSender(config["ServiceBus:Queue"] ?? "after5-events"); var message = new ServiceBusMessage(payload) { MessageId = id.ToString(), Subject = kind, ContentType = "application/json" }; await sender.SendMessageAsync(message, ct); }
    public ValueTask DisposeAsync() => client.DisposeAsync();
}
public sealed class LocalEventPublisher : IEventPublisher { public Task PublishAsync(Guid id, string kind, string payload, CancellationToken ct) => Task.CompletedTask; }
