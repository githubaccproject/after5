using After5.Application;
using After5.Infrastructure;
using Microsoft.EntityFrameworkCore;
namespace After5.Api;

public sealed class OutboxWorker(IServiceScopeFactory scopes, ILogger<OutboxWorker> logger, IConfiguration config) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) { using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(config.GetValue<int?>("Outbox:PollIntervalSeconds") ?? 10, 10, 3600))); while (await timer.WaitForNextTickAsync(stoppingToken)) { try { using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<After5DbContext>(); var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>(); var events = await db.Outbox.Where(e => e.PublishedAt == null).OrderBy(e => e.CreatedAt).Take(25).ToListAsync(stoppingToken); foreach (var item in events) { item.Attempts++; try { await publisher.PublishAsync(item.Id, item.Kind, item.Payload, stoppingToken); item.PublishedAt = DateTimeOffset.UtcNow; } catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning("Outbox delivery failed for {EventId}: {ErrorType}", item.Id, ex.GetType().Name); } await db.SaveChangesAsync(stoppingToken); } } catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError("Outbox cycle failed: {ErrorType}", ex.GetType().Name); } } }
}
