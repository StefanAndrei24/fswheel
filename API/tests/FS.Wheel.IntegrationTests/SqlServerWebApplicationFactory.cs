using FS.Wheel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FS.Wheel.IntegrationTests;

internal sealed class SqlServerWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string AllowedTenantId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";

    private static readonly SemaphoreSlim MigrationLock = new(1, 1);

    private const string TestConnectionStringVariable =
        "FSWHEEL_ACCOUNTS_TEST_SQL_CONNECTION_STRING";

    public SqlServerWebApplicationFactory()
    {
        ConnectionString = ResolveConnectionString();
    }

    public string ConnectionString { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Authentication:TestingBypassAntiforgery", "true");
        builder.UseSetting("ConnectionStrings:Wheel", ConnectionString);
        builder.UseSetting("Authentication:AllowedTenantId", AllowedTenantId);
        builder.UseSetting("Authentication:Development:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = TestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName,
                    _ => { });
        });
    }

    public async Task ApplyMigrationsAsync(CancellationToken cancellationToken)
    {
        await MigrationLock.WaitAsync(cancellationToken);
        try
        {
            await using var scope = Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
            await dbContext.Database.MigrateAsync(cancellationToken);
        }
        finally
        {
            MigrationLock.Release();
        }
    }

    public async Task<IReadOnlyList<string>> GetAppliedMigrationsAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var migrations = await dbContext.Database
            .GetAppliedMigrationsAsync(cancellationToken);
        return migrations.ToArray();
    }

    private static string ResolveConnectionString()
    {
        var configuredConnectionString = Environment.GetEnvironmentVariable(
            TestConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return configuredConnectionString;
        }

        if (OperatingSystem.IsWindows())
        {
            return "Server=(localdb)\\MSSQLLocalDB;Database=FSWheel_AccountsV2_IntegrationTests;"
                + "Integrated Security=True;TrustServerCertificate=True;ConnectRetryCount=0";
        }

        throw new InvalidOperationException(
            $"Set {TestConnectionStringVariable} to a disposable SQL Server database.");
    }
}
