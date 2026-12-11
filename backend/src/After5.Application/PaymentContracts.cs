namespace After5.Application;

public record GatewayOrder(string Id, long Amount, string Currency, string Status, string? SessionId);
public record GatewayPayment(string Id, string OrderId, long Amount, string Currency, string Status);
public record CreateLessonPayment(string? Phone);
public record LessonPaymentView(string Status, long AmountPaise, string Currency, string? OrderId = null, string? PaymentSessionId = null);
public interface IPaymentGateway
{
    bool IsConfigured { get; }
    Task<GatewayOrder> CreateOrderAsync(Guid receipt, Guid customerId, string phone, long amount, CancellationToken ct);
    Task<GatewayOrder?> FetchOrderAsync(string orderId, CancellationToken ct);
    Task<IReadOnlyList<GatewayPayment>> FetchPaymentsAsync(string orderId, CancellationToken ct);
    bool VerifyWebhook(ReadOnlySpan<byte> body, string timestamp, string signature);
}
