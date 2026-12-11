using System.Text.Json;
using System.Text.RegularExpressions;
using After5.Application;
using After5.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace After5.Infrastructure;

public sealed class LessonPaymentService(After5DbContext db, IPaymentGateway gateway, IConfiguration config)
{
    public bool Enabled => bool.TryParse(config["Payments:Enabled"], out var enabled) && enabled && gateway.IsConfigured;
    private void RequireEnabled() { if (!Enabled) throw new DomainException("Payments are not enabled.", 503); }
    private async Task<LessonRequest> Own(Guid requestId, Guid parentId, CancellationToken ct) =>
        await db.Requests.SingleOrDefaultAsync(r => r.Id == requestId && r.ParentId == parentId, ct)
            ?? throw new DomainException("Lesson not found.", 404);
    private static LessonPaymentView View(LessonPayment p, string? session = null, string? status = null)
        => new(status ?? p.Status.ToString(), p.AmountPaise, p.Currency, p.GatewayOrderId, session);

    public async Task<LessonPaymentView> Get(Guid requestId, Guid parentId, CancellationToken ct)
    {
        RequireEnabled();
        var request = await Own(requestId, parentId, ct);
        var p = await db.LessonPayments.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId, ct);
        if (p != null) return View(p);
        if (request.Status != RequestStatus.Accepted) throw new DomainException("Tutor must accept the lesson first.", 409);
        var tutor = await db.Tutors.SingleAsync(t => t.Id == request.TutorId, ct);
        return new("Unpaid", LessonPayment.PriceForOneHour(tutor.HourlyRate), "INR");
    }

    public async Task<LessonPaymentView> Create(Guid requestId, Guid parentId, CreateLessonPayment input, CancellationToken ct)
    {
        RequireEnabled();
        var request = await Own(requestId, parentId, ct);
        if (request.Status != RequestStatus.Accepted) throw new DomainException("Tutor must accept the lesson first.", 409);
        var p = await db.LessonPayments.SingleOrDefaultAsync(x => x.RequestId == requestId, ct);
        if (p != null)
        {
            if (p.Status == LessonPaymentStatus.Paid) return View(p);
            var existing = await gateway.FetchOrderAsync(p.GatewayOrderId ?? CashfreeGateway.OrderId(p.Id), ct);
            if (existing == null) return View(p, status: "ReconciliationRequired");
            return await ApplyOrder(p, existing, true, ct);
        }
        var tutor = await db.Tutors.SingleAsync(t => t.Id == request.TutorId, ct);
        if (tutor.Status != ReviewStatus.Approved || !await db.Users.AnyAsync(u => u.Id == tutor.UserId && !u.IsSuspended, ct))
            throw new DomainException("Tutor is not available.", 409);
        var parent = await db.Users.SingleAsync(u => u.Id == parentId, ct);
        // Google-only accounts may lack a phone. Treat supplied phone only as checkout contact, not verified identity.
        var phone = (parent.Phone ?? input.Phone ?? "").Trim();
        if (phone.StartsWith("+91", StringComparison.Ordinal)) phone = phone[3..];
        if (!Regex.IsMatch(phone, @"^[6-9][0-9]{9}$")) throw new DomainException("Enter a valid Indian mobile number for checkout.");
        p = new LessonPayment { RequestId = requestId, AmountPaise = LessonPayment.PriceForOneHour(tutor.HourlyRate) };
        p.GatewayOrderId = CashfreeGateway.OrderId(p.Id);
        db.LessonPayments.Add(p);
        // Commit reservation before outbound call. Concurrent requests cannot create another order.
        await db.SaveChangesAsync(ct);
        var order = await gateway.CreateOrderAsync(p.Id, parentId, phone, p.AmountPaise, ct);
        return await ApplyOrder(p, order, true, ct);
    }

    public async Task<LessonPaymentView> Verify(Guid requestId, Guid parentId, CancellationToken ct)
    {
        RequireEnabled();
        await Own(requestId, parentId, ct);
        var p = await db.LessonPayments.SingleOrDefaultAsync(x => x.RequestId == requestId, ct)
            ?? throw new DomainException("Payment order not found.", 404);
        if (p.Status == LessonPaymentStatus.Paid) return View(p);
        var order = await gateway.FetchOrderAsync(p.GatewayOrderId ?? CashfreeGateway.OrderId(p.Id), ct);
        return order == null ? View(p, status: "ReconciliationRequired") : await ApplyOrder(p, order, false, ct);
    }

    private static void ValidateOrder(LessonPayment p, GatewayOrder order)
    {
        if (order.Id != p.GatewayOrderId || order.Amount != p.AmountPaise || order.Currency != p.Currency)
            throw new DomainException("Cashfree order does not match the lesson.", 409);
    }

    private async Task<LessonPaymentView> ApplyOrder(LessonPayment p, GatewayOrder order, bool includeSession, CancellationToken ct)
    {
        ValidateOrder(p, order);
        if (p.Status == LessonPaymentStatus.Creating) { p.Status = LessonPaymentStatus.Ready; p.Version++; }
        if (order.Status == "PAID")
        {
            var successful = await gateway.FetchPaymentsAsync(order.Id, ct);
            if (successful.Count != 1) throw new DomainException("Payment confirmation is awaiting reconciliation.", 409);
            Confirm(p, successful[0]);
        }
        await db.SaveChangesAsync(ct);
        if (p.Status == LessonPaymentStatus.Paid) return View(p);
        if (order.Status != "ACTIVE") return View(p, status: "ReconciliationRequired");
        if (includeSession && string.IsNullOrWhiteSpace(order.SessionId))
            throw new DomainException("Cashfree checkout session is unavailable.", 502);
        return View(p, includeSession ? order.SessionId : null);
    }

    public async Task Webhook(byte[] body, string timestamp, string signature, CancellationToken ct)
    {
        // New-checkout flag is not consulted: callbacks remain available while checkout is disabled.
        if (!gateway.VerifyWebhook(body, timestamp, signature)) throw new DomainException("Invalid webhook signature.", 401);
        using var json = JsonDocument.Parse(body);
        if (json.RootElement.GetProperty("type").GetString() != "PAYMENT_SUCCESS_WEBHOOK") return;
        var data = json.RootElement.GetProperty("data");
        var eventOrder = data.GetProperty("order");
        var eventPayment = data.GetProperty("payment");
        if (eventPayment.GetProperty("payment_status").GetString() != "SUCCESS") throw new DomainException("Invalid success event.");
        var orderId = eventOrder.GetProperty("order_id").GetString();
        if (string.IsNullOrWhiteSpace(orderId)) throw new DomainException("Missing order ID.");
        var paymentId = CashfreeGateway.IdAsString(eventPayment.GetProperty("cf_payment_id"));
        if (string.IsNullOrWhiteSpace(paymentId) || paymentId.Length > 100) throw new DomainException("Invalid payment ID.");
        var p = await db.LessonPayments.SingleOrDefaultAsync(x => x.GatewayOrderId == orderId, ct);
        if (p == null) return;
        var eventId = "cashfree:success:" + paymentId;
        if (await db.PaymentWebhookEvents.AnyAsync(e => e.Id == eventId, ct)) return;
        if (CashfreeGateway.ToPaise(eventOrder.GetProperty("order_amount").GetDecimal()) != p.AmountPaise ||
            eventOrder.GetProperty("order_currency").GetString() != p.Currency ||
            CashfreeGateway.ToPaise(eventPayment.GetProperty("payment_amount").GetDecimal()) != p.AmountPaise ||
            eventPayment.GetProperty("payment_currency").GetString() != p.Currency)
            throw new DomainException("Cashfree webhook amount or currency mismatch.", 409);
        // Confirm the signed event independently using the gateway's authoritative order and payment APIs.
        var order = await gateway.FetchOrderAsync(orderId, ct);
        if (order == null || order.Status != "PAID") throw new DomainException("Cashfree confirmation pending.", 409);
        ValidateOrder(p, order);
        var successful = await gateway.FetchPaymentsAsync(orderId, ct);
        if (successful.Count != 1 || successful[0].Id != paymentId)
            throw new DomainException("Cashfree payment requires reconciliation.", 409);
        if (p.Status == LessonPaymentStatus.Creating) { p.Status = LessonPaymentStatus.Ready; p.Version++; }
        Confirm(p, successful[0]);
        db.PaymentWebhookEvents.Add(new() { Id = eventId });
        await db.SaveChangesAsync(ct);
    }
    private void Confirm(LessonPayment p, GatewayPayment result)
    {
        if (result.Status != "SUCCESS") throw new DomainException("Payment has not succeeded.", 409);
        if (!p.Confirm(result.OrderId, result.Id, result.Amount, result.Currency)) return;
        db.Outbox.Add(new() { Kind = "LessonPaymentCaptured", Payload = JsonSerializer.Serialize(new { p.Id, p.RequestId, p.AmountPaise, p.Currency }) });
        db.AuditEvents.Add(new() { EntityId = p.Id, Action = "LessonPaymentCaptured", Details = result.Id });
    }
}
