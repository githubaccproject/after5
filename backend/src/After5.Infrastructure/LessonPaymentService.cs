using System.Text.Json;
using After5.Application;
using After5.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace After5.Infrastructure;

public sealed class LessonPaymentService(After5DbContext db, IPaymentGateway gateway, IConfiguration config)
{
    public bool Enabled => config["Payments:Enabled"] == "true" && gateway.KeyId.StartsWith("rzp_test_", StringComparison.Ordinal);
    private void RequireEnabled() { if (!Enabled) throw new DomainException("Payments are not enabled.", 503); }
    private async Task<LessonRequest> Own(Guid requestId, Guid parentId, CancellationToken ct) =>
        await db.Requests.SingleOrDefaultAsync(r => r.Id == requestId && r.ParentId == parentId, ct)
            ?? throw new DomainException("Lesson not found.", 404);
    private LessonPaymentView View(LessonPayment p) => new(p.Status.ToString(), p.AmountPaise, p.Currency,
        p.Status == LessonPaymentStatus.Ready ? p.GatewayOrderId : null,
        p.Status == LessonPaymentStatus.Ready ? gateway.KeyId : null);
    public async Task<LessonPaymentView> Get(Guid requestId, Guid parentId, CancellationToken ct)
    {
        RequireEnabled();
        var request = await Own(requestId, parentId, ct);
        var payment = await db.LessonPayments.AsNoTracking().SingleOrDefaultAsync(p => p.RequestId == requestId, ct);
        if (payment != null) return View(payment);
        if (request.Status != RequestStatus.Accepted) throw new DomainException("Tutor must accept the lesson first.", 409);
        var tutor = await db.Tutors.SingleAsync(t => t.Id == request.TutorId, ct);
        return new("Unpaid", LessonPayment.PriceForOneHour(tutor.HourlyRate), "INR", null, null);
    }
    public async Task<LessonPaymentView> Create(Guid requestId, Guid parentId, CancellationToken ct)
    {
        RequireEnabled();
        var request = await Own(requestId, parentId, ct);
        if (request.Status != RequestStatus.Accepted) throw new DomainException("Tutor must accept the lesson first.", 409);
        var existing = await db.LessonPayments.SingleOrDefaultAsync(p => p.RequestId == requestId, ct);
        if (existing != null) return View(existing);
        var tutor = await db.Tutors.SingleAsync(t => t.Id == request.TutorId, ct);
        if (tutor.Status != ReviewStatus.Approved || !await db.Users.AnyAsync(u => u.Id == tutor.UserId && !u.IsSuspended, ct))
            throw new DomainException("Tutor is not available.", 409);
        var p = new LessonPayment { RequestId = requestId, AmountPaise = LessonPayment.PriceForOneHour(tutor.HourlyRate) };
        db.LessonPayments.Add(p);
        // Unique RequestId reserves creation before the external call. Do not blindly retry
        // uncertain external creation; reconcile Creating orders by receipt in the dashboard.
        await db.SaveChangesAsync(ct);
        var order = await gateway.CreateOrderAsync(p.Id, p.AmountPaise, ct);
        if (order.Amount != p.AmountPaise || order.Currency != p.Currency || string.IsNullOrWhiteSpace(order.Id))
            throw new DomainException("Unexpected gateway order response.", 502);
        p.GatewayOrderId = order.Id; p.Status = LessonPaymentStatus.Ready; p.Version++;
        await db.SaveChangesAsync(ct);
        return View(p);
    }
    public async Task<LessonPaymentView> Verify(Guid requestId, Guid parentId, VerifyLessonPayment input, CancellationToken ct)
    {
        RequireEnabled();
        await Own(requestId, parentId, ct);
        var p = await db.LessonPayments.SingleOrDefaultAsync(x => x.RequestId == requestId, ct)
            ?? throw new DomainException("Payment order not found.", 404);
        if (p.GatewayOrderId == null || p.GatewayOrderId != input.OrderId ||
            string.IsNullOrEmpty(input.PaymentId) || string.IsNullOrEmpty(input.Signature) ||
            !gateway.VerifyCheckout(p.GatewayOrderId, input.PaymentId, input.Signature))
            throw new DomainException("Invalid payment signature.", 400);
        var result = await gateway.FetchPaymentAsync(input.PaymentId, ct);
        if (result.Id != input.PaymentId || result.OrderId != p.GatewayOrderId ||
            result.Amount != p.AmountPaise || result.Currency != p.Currency)
            throw new DomainException("Payment details do not match.", 409);
        if (result.Status == "captured") Confirm(p, result);
        await db.SaveChangesAsync(ct);
        return View(p);
    }
    public async Task Webhook(byte[] body, string signature, string eventId, CancellationToken ct)
    {
        // Continue to accept callbacks even if new payments have been disabled.
        if (!gateway.VerifyWebhook(body, signature)) throw new DomainException("Invalid webhook signature.", 401);
        if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 128) throw new DomainException("Invalid event ID.");
        using var json = JsonDocument.Parse(body);
        if (json.RootElement.GetProperty("event").GetString() != "payment.captured") return;
        if (await db.PaymentWebhookEvents.AnyAsync(e => e.Id == eventId, ct)) return;
        var result = RazorpayGateway.ParsePayment(json.RootElement.GetProperty("payload").GetProperty("payment").GetProperty("entity"));
        if (result.Status != "captured") throw new DomainException("Payment was not captured.");
        var p = await db.LessonPayments.SingleOrDefaultAsync(x => x.GatewayOrderId == result.OrderId, ct);
        if (p == null) return; // Unrelated gateway orders do not belong to After5.
        Confirm(p, result);
        db.PaymentWebhookEvents.Add(new() { Id = eventId });
        // Single atomic database save; uniqueness and concurrency protect replay and concurrent confirmation.
        await db.SaveChangesAsync(ct);
    }
    private void Confirm(LessonPayment p, GatewayPayment result)
    {
        if (!p.Confirm(result.OrderId, result.Id, result.Amount, result.Currency)) return;
        db.Outbox.Add(new() { Kind = "LessonPaymentCaptured", Payload = JsonSerializer.Serialize(new { p.Id, p.RequestId, p.AmountPaise, p.Currency }) });
        db.AuditEvents.Add(new() { EntityId = p.Id, Action = "LessonPaymentCaptured", Details = result.Id });
    }
}
