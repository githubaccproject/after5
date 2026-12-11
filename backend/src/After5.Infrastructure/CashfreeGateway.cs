using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using After5.Application;
using After5.Domain;
using Microsoft.Extensions.Configuration;

namespace After5.Infrastructure;

public sealed class CashfreeGateway(HttpClient client, IConfiguration config) : IPaymentGateway
{
    private string ClientId => config["Payments:Cashfree:ClientId"] ?? "";
    private string Secret => config["Payments:Cashfree:ClientSecret"] ?? "";
    public bool IsConfigured => string.Equals(config["Payments:Cashfree:Environment"], "Sandbox", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(Secret);
    // Sandbox endpoint is hard-coded: this release cannot initiate a live charge.
    private const string BaseUrl = "https://sandbox.cashfree.com/pg/";
    public static string OrderId(Guid receipt) => "after5_" + receipt.ToString("N");
    public static long ToPaise(decimal amount)
    {
        var paise = amount * 100m;
        if (paise <= 0 || paise != decimal.Truncate(paise) || paise > long.MaxValue)
            throw new DomainException("Invalid gateway amount.", 502);
        return (long)paise;
    }
    private async Task<JsonDocument?> Send(HttpMethod method, string path, object? body, Guid? idempotencyKey, bool allowNotFound, CancellationToken ct)
    {
        if (!IsConfigured) throw new DomainException("Cashfree sandbox is not configured.", 503);
        using var request = new HttpRequestMessage(method, BaseUrl + path);
        request.Headers.Add("x-client-id", ClientId);
        request.Headers.Add("x-client-secret", Secret);
        request.Headers.Add("x-api-version", "2025-01-01");
        request.Headers.Add("accept", "application/json");
        if (idempotencyKey.HasValue) request.Headers.Add("x-idempotency-key", idempotencyKey.Value.ToString());
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) throw new DomainException("Cashfree request failed. Check payment status before retrying.", 502);
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
    }
    private static GatewayOrder ParseOrder(JsonElement p) => new(p.GetProperty("order_id").GetString()!,
        ToPaise(p.GetProperty("order_amount").GetDecimal()), p.GetProperty("order_currency").GetString()!,
        p.GetProperty("order_status").GetString()!,
        p.TryGetProperty("payment_session_id", out var session) ? session.GetString() : null);
    public async Task<GatewayOrder> CreateOrderAsync(Guid receipt, Guid customerId, string phone, long amount, CancellationToken ct)
    {
        using var json = await Send(HttpMethod.Post, "orders", new
        {
            order_id = OrderId(receipt),
            order_amount = amount / 100m,
            order_currency = "INR",
            customer_details = new { customer_id = customerId.ToString("N"), customer_phone = phone }
        }, receipt, false, ct);
        return ParseOrder(json!.RootElement);
    }
    private static string PathFor(string orderId)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(orderId, @"^after5_[a-f0-9]{32}$"))
            throw new DomainException("Invalid Cashfree order identifier.");
        return "orders/" + orderId;
    }
    public async Task<GatewayOrder?> FetchOrderAsync(string orderId, CancellationToken ct)
    {
        using var json = await Send(HttpMethod.Get, PathFor(orderId), null, null, true, ct);
        return json == null ? null : ParseOrder(json.RootElement);
    }
    public async Task<IReadOnlyList<GatewayPayment>> FetchPaymentsAsync(string orderId, CancellationToken ct)
    {
        using var json = await Send(HttpMethod.Get, PathFor(orderId) + "/payments", null, null, false, ct);
        return json!.RootElement.EnumerateArray()
            .Where(p => p.GetProperty("payment_status").GetString() == "SUCCESS")
            .Select(p => new GatewayPayment(IdAsString(p.GetProperty("cf_payment_id")),
                p.GetProperty("order_id").GetString()!, ToPaise(p.GetProperty("payment_amount").GetDecimal()),
                p.GetProperty("payment_currency").GetString()!, "SUCCESS")).ToArray();
    }
    public static string IdAsString(JsonElement id) => id.ValueKind == JsonValueKind.String ? id.GetString()! : id.GetRawText();
    public bool VerifyWebhook(ReadOnlySpan<byte> body, string timestamp, string signature)
        => IsConfigured && ValidSignature(Secret, body, timestamp, signature);
    public static bool ValidSignature(string secret, ReadOnlySpan<byte> body, string timestamp, string signature)
    {
        if (string.IsNullOrWhiteSpace(secret) || timestamp.Length is < 1 or > 20 ||
            !timestamp.All(char.IsAsciiDigit) || signature.Length != 44) return false;
        try
        {
            var prefix = Encoding.UTF8.GetBytes(timestamp);
            var input = new byte[prefix.Length + body.Length];
            prefix.CopyTo(input, 0); body.CopyTo(input.AsSpan(prefix.Length));
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), input);
            return CryptographicOperations.FixedTimeEquals(expected, Convert.FromBase64String(signature));
        }
        catch (FormatException) { return false; }
    }
}
