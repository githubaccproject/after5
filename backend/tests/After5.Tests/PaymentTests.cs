using System.Security.Cryptography;
using System.Text;
using After5.Domain;
using After5.Infrastructure;
using Xunit;

namespace After5.Tests;

public class PaymentTests
{
    [Fact] public void OneHourPricingUsesPaise() => Assert.Equal(45000L, LessonPayment.PriceForOneHour(450));
    [Fact] public void ConfirmationIsIdempotent()
    {
        var p = new LessonPayment { GatewayOrderId = "order_1", AmountPaise = 45000, Status = LessonPaymentStatus.Ready };
        Assert.True(p.Confirm("order_1", "pay_1", 45000, "INR"));
        Assert.False(p.Confirm("order_1", "pay_1", 45000, "INR"));
        Assert.Throws<DomainException>(() => p.Confirm("order_1", "pay_2", 45000, "INR"));
    }
    [Fact] public void AmountMismatchIsRejected()
    {
        var p = new LessonPayment { GatewayOrderId = "order_1", AmountPaise = 45000, Status = LessonPaymentStatus.Ready };
        Assert.Throws<DomainException>(() => p.Confirm("order_1", "pay_1", 1, "INR"));
        Assert.Equal(LessonPaymentStatus.Ready, p.Status);
    }
    [Fact] public void CashfreeWebhookSignatureUsesTimestampAndRawBytes()
    {
        var body = Encoding.UTF8.GetBytes("{\"amount\":450.00}");
        const string timestamp = "1796950000000";
        var signature = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes("test-secret"), Encoding.UTF8.GetBytes(timestamp).Concat(body).ToArray()));
        Assert.True(CashfreeGateway.ValidSignature("test-secret", body, timestamp, signature));
        Assert.False(CashfreeGateway.ValidSignature("test-secret", Encoding.UTF8.GetBytes("{\"amount\":450}"), timestamp, signature));
        Assert.False(CashfreeGateway.ValidSignature("test-secret", body, "1796950000001", signature));
        Assert.False(CashfreeGateway.ValidSignature("test-secret", body, timestamp, new string('!', 44)));
    }
    [Fact] public void CashfreeRupeesConvertExactlyToPaise()
    {
        Assert.Equal(45025L, CashfreeGateway.ToPaise(450.25m));
        Assert.Throws<DomainException>(() => CashfreeGateway.ToPaise(450.251m));
    }
}
