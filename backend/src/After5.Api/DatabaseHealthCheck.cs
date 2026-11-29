using After5.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;
namespace After5.Api;

public sealed class DatabaseHealthCheck(After5DbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) { try { return await db.Database.CanConnectAsync(cancellationToken) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Database unavailable"); } catch { return HealthCheckResult.Unhealthy("Database unavailable"); } }
}
