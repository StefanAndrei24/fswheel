using FS.Wheel.Core.Draws;
using FS.Wheel.Core.History;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Memberships;
using FS.Wheel.Core.Projects;
using FS.Wheel.Core.Rounds;
using FS.Wheel.Core.Submissions;
using FS.Wheel.Infrastructure.Draws;
using FS.Wheel.Infrastructure.History;
using FS.Wheel.Infrastructure.Identity;
using FS.Wheel.Infrastructure.Memberships;
using FS.Wheel.Infrastructure.Persistence;
using FS.Wheel.Infrastructure.Projects;
using FS.Wheel.Infrastructure.Rounds;
using FS.Wheel.Infrastructure.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace FS.Wheel.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<WheelDbContext>(options =>
            options.UseSqlServer(connectionString, ConfigureSqlServer));
        services.AddScoped<IUserSessionService, UserSessionService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IProjectHistoryService, ProjectHistoryService>();
        services.AddScoped<IProjectMembershipService, ProjectMembershipService>();
        services.AddSingleton<IMembershipChangePublisher, NoOpMembershipChangePublisher>();
        services.AddScoped<IProductSpaceAccessService, ProductSpaceAccessService>();
        services.AddScoped<IProductSpaceService, ProductSpaceService>();
        services.AddScoped<IReleaseRoundService, ReleaseRoundService>();
        services.AddScoped<ISubmissionService, SubmissionService>();
        services.AddSingleton<IRandomSelector, CryptographicRandomSelector>();
        services.AddScoped<IDrawService, DrawService>();

        return services;
    }

    internal static void ConfigureSqlServer(SqlServerDbContextOptionsBuilder options)
    {
        options.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null);
    }
}
