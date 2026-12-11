namespace After5.Application;

public record GatewayOrder(string Id, long Amount, string Currency);
public record GatewayPayment(string Id, string OrderId, long Amount, string Currency, string Status);
public record VerifyLessonPayment(string OrderId, string PaymentId, string Signature);
public record LessonPaymentView(string Status, long AmountPaise, string Currency, string? OrderId, string? KeyId);
public interface IPaymentGateway
{
    string KeyId { get; }
    Task<GatewayOrder> CreateOrderAsync(Guid receipt, long amount, CancellationToken ct);
    Task<GatewayPayment> FetchPaymentAsync(string paymentId, CancellationToken ct);
    bool VerifyCheckout(string orderId, string paymentId, string signature);
    bool VerifyWebhook(ReadOnlySpan<byte> body, string signature);
}
