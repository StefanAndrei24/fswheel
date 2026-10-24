using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class DomainSchemaTests
{
    [Fact]
    public async Task DomainSchemaCanBeCreatedFromZeroWithExpectedIndexes()
    {
        await using var application = new SqlServerWebApplicationFactory();
        var connectionBuilder = new SqlConnectionStringBuilder(application.ConnectionString)
        {
            InitialCatalog = $"FSWheel_Schema_{Guid.NewGuid():N}",
        };
        var options = new DbContextOptionsBuilder<WheelDbContext>()
            .UseSqlServer(connectionBuilder.ConnectionString)
            .Options;

        await using var dbContext = new WheelDbContext(options);
        try
        {
            await dbContext.Database.MigrateAsync(TestContext.Current.CancellationToken);

            var indexNames = await dbContext.Database.SqlQueryRaw<string>(
                    "SELECT [name] AS [Value] FROM sys.indexes WHERE [name] IS NOT NULL")
                .ToListAsync(TestContext.Current.CancellationToken);

            Assert.Contains("UX_Users_TenantId_EntraObjectId", indexNames);
            Assert.Contains("UX_ProjectMemberships_CurrentUser", indexNames);
            Assert.Contains("UX_ProjectMemberships_CurrentInvitedEmail", indexNames);
            Assert.Contains("UX_ReleaseRounds_OneActivePerProductSpace", indexNames);
            Assert.Contains("UX_Submissions_ActiveUser", indexNames);
            Assert.Contains("UX_Submissions_ActiveNormalizedName", indexNames);
            Assert.Contains("UX_IdempotencyRecords_Actor_Operation_Key", indexNames);
        }
        finally
        {
            await dbContext.Database.EnsureDeletedAsync(
                TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task StableEntraIdentityIsUniqueWithinATenant()
    {
        await using var application = await CreateApplicationAsync();
        var tenantId = Guid.NewGuid();
        var objectId = Guid.NewGuid();

        await AssertDatabaseConstraintAsync(
            application,
            dbContext =>
            {
                dbContext.Users.AddRange(
                    CreateUser(tenantId, objectId, "one"),
                    CreateUser(tenantId, objectId, "two"));
            });
    }

    [Fact]
    public async Task CurrentMembershipIsUniqueForUserAndInvitationEmail()
    {
        await using var application = await CreateApplicationAsync();
        var productSpace = CreateProductSpace();
        var user = CreateUser(Guid.NewGuid(), Guid.NewGuid(), "member");

        await AssertDatabaseConstraintAsync(
            application,
            dbContext =>
            {
                dbContext.AddRange(productSpace, user);
                dbContext.ProjectMemberships.AddRange(
                    new ProjectMembership(
                        Guid.NewGuid(),
                        productSpace.Id,
                        user.Id,
                        "member@example.test",
                        "MEMBER@EXAMPLE.TEST",
                        ProjectMembershipRole.Member,
                        MembershipStatus.Active,
                        UtcNow),
                    new ProjectMembership(
                        Guid.NewGuid(),
                        productSpace.Id,
                        user.Id,
                        "other@example.test",
                        "OTHER@EXAMPLE.TEST",
                        ProjectMembershipRole.Manager,
                        MembershipStatus.Active,
                        UtcNow));
            });

        productSpace = CreateProductSpace();
        await AssertDatabaseConstraintAsync(
            application,
            dbContext =>
            {
                dbContext.ProductSpaces.Add(productSpace);
                dbContext.ProjectMemberships.AddRange(
                    new ProjectMembership(
                        Guid.NewGuid(),
                        productSpace.Id,
                        userId: null,
                        "invite@example.test",
                        "INVITE@EXAMPLE.TEST",
                        ProjectMembershipRole.Member,
                        MembershipStatus.Pending,
                        UtcNow),
                    new ProjectMembership(
                        Guid.NewGuid(),
                        productSpace.Id,
                        userId: null,
                        "INVITE@example.test",
                        "INVITE@EXAMPLE.TEST",
                        ProjectMembershipRole.Manager,
                        MembershipStatus.Pending,
                        UtcNow));
            });
    }

    [Fact]
    public async Task ProductSpaceCanHaveOnlyOneActiveRound()
    {
        await using var application = await CreateApplicationAsync();
        var productSpace = CreateProductSpace();

        await ExecuteAsync(
            application,
            async dbContext =>
            {
                dbContext.Add(productSpace);
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

                var completedRound = CreateRound(productSpace.Id, sequence: 1);
                dbContext.Add(completedRound);
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE [ReleaseRounds] SET [Status] = {(int)RoundStatus.Completed} WHERE [Id] = {completedRound.Id}",
                    TestContext.Current.CancellationToken);
                dbContext.ChangeTracker.Clear();

                dbContext.Add(CreateRound(productSpace.Id, sequence: 2));
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

        await AssertDatabaseConstraintAsync(
            application,
            dbContext => dbContext.Add(CreateRound(productSpace.Id, sequence: 3)));
    }

    [Fact]
    public async Task SoftDeletedSubmissionAllowsReplacementButActiveNameStaysUnique()
    {
        await using var application = await CreateApplicationAsync();
        var productSpace = CreateProductSpace();
        var firstUser = CreateUser(Guid.NewGuid(), Guid.NewGuid(), "first");
        var secondUser = CreateUser(Guid.NewGuid(), Guid.NewGuid(), "second");
        var round = CreateRound(productSpace.Id, sequence: 1);

        await ExecuteAsync(
            application,
            async dbContext =>
            {
                dbContext.AddRange(productSpace, firstUser, secondUser, round);
                var deletedSubmission = new Submission(
                    Guid.NewGuid(),
                    round.Id,
                    firstUser.Id,
                    "Aurora",
                    "AURORA",
                    UtcNow);
                deletedSubmission.Delete(UtcNow.AddMinutes(1));
                dbContext.Add(deletedSubmission);
                dbContext.Add(new Submission(
                    Guid.NewGuid(),
                    round.Id,
                    firstUser.Id,
                    "Aurora",
                    "AURORA",
                    UtcNow.AddMinutes(2)));
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

        await AssertDatabaseConstraintAsync(
            application,
            dbContext => dbContext.Add(new Submission(
                Guid.NewGuid(),
                round.Id,
                secondUser.Id,
                "aurora",
                "AURORA",
                UtcNow.AddMinutes(3))));
    }

    [Fact]
    public async Task ProductSpaceRowVersionDetectsConcurrentUpdates()
    {
        await using var application = await CreateApplicationAsync();
        var productSpace = CreateProductSpace();
        await ExecuteAsync(
            application,
            async dbContext =>
            {
                dbContext.Add(productSpace);
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

        await using var firstScope = application.Services.CreateAsyncScope();
        await using var secondScope = application.Services.CreateAsyncScope();
        var firstContext = firstScope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var secondContext = secondScope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var firstCopy = await firstContext.ProductSpaces.SingleAsync(
            item => item.Id == productSpace.Id,
            TestContext.Current.CancellationToken);
        var secondCopy = await secondContext.ProductSpaces.SingleAsync(
            item => item.Id == productSpace.Id,
            TestContext.Current.CancellationToken);

        firstCopy.Archive(UtcNow.AddMinutes(1));
        secondCopy.Archive(UtcNow.AddMinutes(2));
        await firstContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            secondContext.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentAggregatesUseRowVersionAndRelationshipsRestrictDelete()
    {
        await using var application = await CreateApplicationAsync();
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();

        foreach (var entityType in new[] { typeof(ProductSpace), typeof(ReleaseRound) })
        {
            var rowVersion = dbContext.Model.FindEntityType(entityType)!
                .FindProperty(nameof(ProductSpace.RowVersion));

            Assert.NotNull(rowVersion);
            Assert.True(rowVersion.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, rowVersion.ValueGenerated);
        }

        Assert.All(
            dbContext.Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()),
            foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
    }

    [Fact]
    public async Task IdempotencyKeyIsUniqueForActorAndOperation()
    {
        await using var application = await CreateApplicationAsync();
        var user = CreateUser(Guid.NewGuid(), Guid.NewGuid(), "actor");

        await AssertDatabaseConstraintAsync(
            application,
            dbContext =>
            {
                dbContext.Add(user);
                dbContext.IdempotencyRecords.AddRange(
                    new IdempotencyRecord(
                        Guid.NewGuid(),
                        user.Id,
                        "round.draw",
                        "same-key",
                        "request-hash",
                        UtcNow),
                    new IdempotencyRecord(
                        Guid.NewGuid(),
                        user.Id,
                        "round.draw",
                        "same-key",
                        "request-hash",
                        UtcNow));
            });
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 8, 30, 12, 0, 0, TimeSpan.Zero);

    private static User CreateUser(Guid tenantId, Guid objectId, string suffix)
    {
        return new User(
            Guid.NewGuid(),
            tenantId,
            objectId,
            $"{suffix}@example.test",
            $"{suffix.ToUpperInvariant()}@EXAMPLE.TEST",
            suffix,
            SystemRole.User,
            UtcNow);
    }

    private static ProductSpace CreateProductSpace()
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new ProductSpace(Guid.NewGuid(), $"Product {suffix}", suffix, UtcNow);
    }

    private static ReleaseRound CreateRound(Guid productSpaceId, int sequence)
    {
        return new ReleaseRound(
            Guid.NewGuid(),
            productSpaceId,
            sequence,
            'A',
            prompt: null,
            ReleaseRound.DefaultSpinDurationMs,
            deadlineAtUtc: null,
            UtcNow);
    }

    private static async Task<SqlServerWebApplicationFactory> CreateApplicationAsync()
    {
        var application = new SqlServerWebApplicationFactory();
        await application.ApplyMigrationsAsync(TestContext.Current.CancellationToken);
        return application;
    }

    private static async Task AssertDatabaseConstraintAsync(
        SqlServerWebApplicationFactory application,
        Action<WheelDbContext> arrange)
    {
        await Assert.ThrowsAsync<DbUpdateException>(() => ExecuteAsync(
            application,
            async dbContext =>
            {
                arrange(dbContext);
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            }));
    }

    private static async Task ExecuteAsync(
        SqlServerWebApplicationFactory application,
        Func<WheelDbContext, Task> operation)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        await operation(dbContext);
    }
}
