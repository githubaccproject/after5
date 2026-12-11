using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using After5.Application;
using After5.Domain;
using Microsoft.Extensions.Configuration;

namespace After5.Infrastructure;

public sealed class RazorpayGateway(HttpClient client, IConfiguration config) : IPaymentGateway
{
    public string KeyId => config["Payments:Razorpay:KeyId"] ?? "";
    private string Secret => config["Payments:Razorpay:KeySecret"] ?? "";
    private string WebhookSecret => config["Payments:Razorpay:WebhookSecret"] ?? "";
    private void EnsureConfigured()
    {
        // Phase one is intentionally test-mode only.
        if (!KeyId.StartsWith("rzp_test_", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(Secret) || string.IsNullOrWhiteSpace(WebhookSecret))
            throw new DomainException("Test payment gateway is not configured.", 503);
    }
    private async Task<JsonDocument> Send(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        EnsureConfigured();
        using var request = new HttpRequestMessage(method, "https://api.razorpay.com/v1/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{KeyId}:{Secret}")));
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new DomainException("Payment provider request failed. Contact support if it persists.", 502);
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
    }
    public async Task<GatewayOrder> CreateOrderAsync(Guid receipt, long amount, CancellationToken ct)
    {
        using var json = await Send(HttpMethod.Post, "orders",
            new { amount, currency = "INR", receipt = receipt.ToString("N"), partial_payment = false }, ct);
        var p = json.RootElement;
        return new(p.GetProperty("id").GetString()!, p.GetProperty("amount").GetInt64(), p.GetProperty("currency").GetString()!);
    }
    public async Task<GatewayPayment> FetchPaymentAsync(string paymentId, CancellationToken ct)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(paymentId, @"^pay_[A-Za-z0-9]{1,80}$"))
            throw new DomainException("Invalid payment ID.");
        using var json = await Send(HttpMethod.Get, "payments/" + paymentId, null, ct);
        return ParsePayment(json.RootElement);
    }
    public static GatewayPayment ParsePayment(JsonElement p) => new(p.GetProperty("id").GetString()!,
        p.GetProperty("order_id").GetString()!, p.GetProperty("amount").GetInt64(),
        p.GetProperty("currency").GetString()!, p.GetProperty("status").GetString()!);
    public bool VerifyCheckout(string orderId, string paymentId, string signature)
    {
        EnsureConfigured();
        return ValidSignature(Secret, Encoding.UTF8.GetBytes($"{orderId}|{paymentId}"), signature);
    }
    public bool VerifyWebhook(ReadOnlySpan<byte> body, string signature)
    {
        EnsureConfigured();
        return ValidSignature(WebhookSecret, body, signature);
    }
    public static bool ValidSignature(string secret, ReadOnlySpan<byte> body, string signature)
    {
        if (string.IsNullOrWhiteSpace(secret) || signature.Length != 64) return false;
        try
        {
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
            return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(signature));
        }
        catch (FormatException) { return false; }
    }
}
