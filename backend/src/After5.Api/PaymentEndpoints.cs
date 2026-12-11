using System.Security.Claims;
using After5.Application;
using After5.Domain;
using After5.Infrastructure;

namespace After5.Api;

public static class PaymentEndpoints
{
    public static void MapPayments(this WebApplication app)
    {
        var group = app.MapGroup("/api/payments").RequireAuthorization(p => p.RequireRole("Parent"));
        group.MapGet("/enabled", (LessonPaymentService service) => new { enabled = service.Enabled });
        group.MapGet("/lessons/{id:guid}", (Guid id, ClaimsPrincipal actor, LessonPaymentService service, CancellationToken ct) =>
            service.Get(id, Actor.Id(actor), ct));
        group.MapPost("/lessons/{id:guid}/order", (Guid id, ClaimsPrincipal actor, CreateLessonPayment input, LessonPaymentService service, CancellationToken ct) =>
            service.Create(id, Actor.Id(actor), input, ct));
        group.MapPost("/lessons/{id:guid}/verify", (Guid id, VerifyLessonPayment input, ClaimsPrincipal actor, LessonPaymentService service, CancellationToken ct) =>
            service.Verify(id, Actor.Id(actor), input, ct));
        app.MapPost("/api/payments/webhook", async (HttpRequest request, LessonPaymentService service, CancellationToken ct) =>
        {
            const int limit = 256 * 1024;
            if (request.ContentLength > limit) return Results.StatusCode(413);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int count;
            while ((count = await request.Body.ReadAsync(chunk.AsMemory(), ct)) != 0)
            {
                if (buffer.Length + count > limit) return Results.StatusCode(413);
                await buffer.WriteAsync(chunk.AsMemory(0, count), ct);
            }
            await service.Webhook(buffer.ToArray(), request.Headers["x-webhook-timestamp"].ToString(),
                request.Headers["x-webhook-signature"].ToString(), ct);
            return Results.Ok();
        }).AllowAnonymous();
    }
}
