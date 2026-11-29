using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace After5.Infrastructure;

public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<After5DbContext>
{
    public After5DbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<After5DbContext>().UseNpgsql(Environment.GetEnvironmentVariable("AFTER5_MIGRATION_CONNECTION") ?? "Host=localhost;Database=after5;Username=after5;Password=design-time-only").Options);
}
