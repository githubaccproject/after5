namespace After5.Domain;

public enum LessonPaymentStatus { Creating, Ready, Paid }

public sealed class LessonPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public long AmountPaise { get; set; }
    public string Currency { get; set; } = "INR";
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public LessonPaymentStatus Status { get; set; }
    public int Version { get; set; }
    public long CreatedAtUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static long PriceForOneHour(int hourlyRate) =>
        hourlyRate is >= 100 and <= 10000 ? checked(hourlyRate * 100L)
            : throw new DomainException("Tutor rate is invalid.", 409);

    public bool Confirm(string orderId, string paymentId, long amount, string currency)
    {
        if (GatewayOrderId != orderId || AmountPaise != amount || Currency != currency ||
            string.IsNullOrWhiteSpace(paymentId))
            throw new DomainException("Payment does not match the lesson order.", 409);
        if (Status == LessonPaymentStatus.Paid)
        {
            if (GatewayPaymentId != paymentId) throw new DomainException("Different payment already recorded.", 409);
            return false;
        }
        if (Status != LessonPaymentStatus.Ready) throw new DomainException("Order is not ready.", 409);
        GatewayPaymentId = paymentId;
        Status = LessonPaymentStatus.Paid;
        Version++;
        return true;
    }
}

public sealed class PaymentWebhookEvent
{
    public string Id { get; set; } = "";
    public long ReceivedAtUnix { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
