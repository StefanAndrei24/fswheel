using FS.Wheel.Infrastructure.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FS.Wheel.Infrastructure.Persistence;

public sealed class WheelDbContextFactory : IDesignTimeDbContextFactory<WheelDbContext>
{
    public WheelDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Wheel");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__Wheel before running Entity Framework commands.");
        }

        var options = new DbContextOptionsBuilder<WheelDbContext>()
            .UseSqlServer(
                connectionString,
                InfrastructureServiceCollectionExtensions.ConfigureSqlServer)
            .Options;

        return new WheelDbContext(options);
    }
}
