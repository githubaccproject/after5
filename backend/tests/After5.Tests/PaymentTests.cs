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
    [Fact] public void SignatureRejectsTampering()
    {
        var data = Encoding.UTF8.GetBytes("order_1|pay_1");
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("test-secret"), data));
        Assert.True(RazorpayGateway.ValidSignature("test-secret", data, signature));
        Assert.False(RazorpayGateway.ValidSignature("test-secret", Encoding.UTF8.GetBytes("order_1|pay_2"), signature));
        Assert.False(RazorpayGateway.ValidSignature("test-secret", data, new string('z', 64)));
    }
}
