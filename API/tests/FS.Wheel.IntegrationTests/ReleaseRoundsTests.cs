using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Api.Contracts.Rounds;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class ReleaseRoundsTests
{
    [Fact]
    public async Task AdministratorCanConfigureOpenLockAndCancelARoundWithAudit()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Round lifecycle");
        await SeedAsync(application, project);

        var created = await CreateRoundAsync(client, admin, project.Id, "A");
        Assert.Equal("Draft", created.Status);
        Assert.True(created.CanConfigure);
        Assert.True(created.CanOpen);

        using var updateRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/rounds/{created.Id:D}",
            admin,
            new UpdateReleaseRoundRequest(
                "B",
                "  Name the payment release  ",
                7000,
                UtcNow.AddDays(1)),
            created.ETag);
        using var updateResponse = await client.SendAsync(
            updateRequest,
            TestContext.Current.CancellationToken);
        var updated = await ReadRoundAsync(updateResponse);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal("B", updated.RequiredLetter);
        Assert.Equal("Name the payment release", updated.Prompt);

        var opened = await TransitionAsync(client, admin, updated, "open");
        Assert.Equal("Open", opened.Status);
        Assert.False(opened.CanConfigure);
        Assert.True(opened.CanLock);

        using var invalidUpdateRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/rounds/{opened.Id:D}",
            admin,
            new UpdateReleaseRoundRequest("C", null, 5000, null),
            opened.ETag);
        using var invalidUpdateResponse = await client.SendAsync(
            invalidUpdateRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, invalidUpdateResponse.StatusCode);
        Assert.Equal(
            "round.invalid_state",
            await ReadProblemCodeAsync(invalidUpdateResponse));

        var locked = await TransitionAsync(client, admin, opened, "lock");
        Assert.Equal("Locked", locked.Status);
        Assert.True(locked.CanCancel);

        var cancelled = await TransitionAsync(client, admin, locked, "cancel");
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.False(cancelled.CanCancel);

        using var overviewRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/rounds/current",
            admin);
        using var overviewResponse = await client.SendAsync(
            overviewRequest,
            TestContext.Current.CancellationToken);
        var overview = await overviewResponse.Content
            .ReadFromJsonAsync<ReleaseRoundOverviewResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, overviewResponse.StatusCode);
        Assert.Null(overview!.ActiveRound);
        Assert.Equal("C", overview.SuggestedLetter);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var actions = await dbContext.AuditEvents
            .Where(audit => audit.RoundId == created.Id)
            .OrderBy(audit => audit.OccurredAtUtc)
            .Select(audit => audit.Action)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            [
                "round.created",
                "round.configured",
                "round.opened",
                "round.locked",
                "round.cancelled",
            ],
            actions);
    }

    [Fact]
    public async Task StaleRoundETagReturnsConflictWithCurrentVersion()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Round concurrency");
        await SeedAsync(application, project);
        var created = await CreateRoundAsync(client, admin, project.Id, "A");

        var opened = await TransitionAsync(client, admin, created, "open");
        using var staleRequest = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/rounds/{created.Id:D}/cancel",
            admin,
            content: null,
            created.ETag);
        using var staleResponse = await client.SendAsync(
            staleRequest,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        using var problem = await JsonDocument.ParseAsync(
            await staleResponse.Content.ReadAsStreamAsync(
                TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(
            "round.concurrency_conflict",
            problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            opened.ETag,
            problem.RootElement.GetProperty("currentETag").GetString());
    }

    [Fact]
    public async Task ConcurrentCreateAllowsOnlyOneActiveRound()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        await GetCurrentUserAsync(client, admin);
        var project = CreateProductSpace("Concurrent round");
        await SeedAsync(application, project);

        using var firstRequest = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{project.Id:D}/rounds",
            admin,
            new CreateReleaseRoundRequest("A", null, 5000, null));
        using var secondRequest = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{project.Id:D}/rounds",
            admin,
            new CreateReleaseRoundRequest("B", null, 5000, null));

        var responses = await Task.WhenAll(
            client.SendAsync(firstRequest, TestContext.Current.CancellationToken),
            client.SendAsync(secondRequest, TestContext.Current.CancellationToken));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];

        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.ReleaseRounds.CountAsync(
                round => round.ProductSpaceId == project.Id
                    && round.Status <= RoundStatus.Spinning,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MemberCanReadButCannotManageTheCurrentRound()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var memberIdentity = TestIdentity.Create(SystemRole.User);
        var member = await GetCurrentUserAsync(client, memberIdentity);
        var project = CreateProductSpace("Readable round");
        var round = CreateRound(project.Id, 'A');
        var membership = new ProjectMembership(
            Guid.NewGuid(),
            project.Id,
            member.Id,
            invitedEmail: null,
            normalizedInvitedEmail: null,
            ProjectMembershipRole.Member,
            MembershipStatus.Active,
            UtcNow);
        await SeedAsync(application, project, round, membership);

        using var overviewRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/rounds/current",
            memberIdentity);
        using var overviewResponse = await client.SendAsync(
            overviewRequest,
            TestContext.Current.CancellationToken);
        var overview = await overviewResponse.Content
            .ReadFromJsonAsync<ReleaseRoundOverviewResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, overviewResponse.StatusCode);
        Assert.False(overview!.CanManage);
        Assert.False(overview.ActiveRound!.CanOpen);

        using var openRequest = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/rounds/{round.Id:D}/open",
            memberIdentity,
            content: null,
            FormatETag(round.RowVersion));
        using var openResponse = await client.SendAsync(
            openRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, openResponse.StatusCode);
    }

    [Fact]
    public async Task LetterSuggestionStopsAfterZInsteadOfWrapping()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Alphabet boundary");
        var previous = CreateRound(project.Id, 'Z');
        previous.Cancel(UtcNow.AddMinutes(1));
        await SeedAsync(application, project, previous);

        using var request = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/rounds/current",
            admin);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var overview = await response.Content
            .ReadFromJsonAsync<ReleaseRoundOverviewResponse>(
                TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(overview!.SuggestedLetter);
        Assert.Null(overview.ActiveRound);
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static async Task<ReleaseRoundResponse> CreateRoundAsync(
        HttpClient client,
        TestIdentity identity,
        Guid projectId,
        string letter)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{projectId:D}/rounds",
            identity,
            new CreateReleaseRoundRequest(letter, "Release name", 5000, null));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var round = await ReadRoundAsync(response);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return round;
    }

    private static async Task<ReleaseRoundResponse> TransitionAsync(
        HttpClient client,
        TestIdentity identity,
        ReleaseRoundResponse round,
        string transition)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/rounds/{round.Id:D}/{transition}",
            identity,
            content: null,
            round.ETag);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var updated = await ReadRoundAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return updated;
    }

    private static async Task<ReleaseRoundResponse> ReadRoundAsync(
        HttpResponseMessage response)
    {
        var round = await response.Content.ReadFromJsonAsync<ReleaseRoundResponse>(
            TestContext.Current.CancellationToken);
        return Assert.IsType<ReleaseRoundResponse>(round);
    }

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var problem = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(
                TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        return problem.RootElement.GetProperty("code").GetString();
    }

    private static async Task<CurrentUserResponse> GetCurrentUserAsync(
        HttpClient client,
        TestIdentity identity)
    {
        using var request = CreateRequest(HttpMethod.Get, "/api/v1/me", identity);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var profile = await response.Content.ReadFromJsonAsync<CurrentUserResponse>(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<CurrentUserResponse>(profile);
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        TestIdentity identity,
        object? content = null,
        string? etag = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(
            TestAuthenticationHandler.TenantHeader,
            SqlServerWebApplicationFactory.AllowedTenantId);
        request.Headers.Add(
            TestAuthenticationHandler.ObjectHeader,
            identity.ObjectId.ToString("D"));
        request.Headers.Add(TestAuthenticationHandler.EmailHeader, identity.Email);
        request.Headers.Add(TestAuthenticationHandler.DisplayNameHeader, identity.DisplayName);
        request.Headers.Add(TestAuthenticationHandler.RoleHeader, identity.Role.ToString());
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
        if (content is not null)
        {
            request.Content = JsonContent.Create(content);
        }

        return request;
    }

    private static ProductSpace CreateProductSpace(string name)
    {
        return new ProductSpace(
            Guid.NewGuid(),
            name,
            Guid.NewGuid().ToString("N"),
            UtcNow);
    }

    private static ReleaseRound CreateRound(Guid projectId, char letter)
    {
        return new ReleaseRound(
            Guid.NewGuid(),
            projectId,
            1,
            letter,
            "Release name",
            ReleaseRound.DefaultSpinDurationMs,
            null,
            UtcNow);
    }

    private static string FormatETag(byte[] rowVersion)
    {
        return $"\"{Convert.ToBase64String(rowVersion)}\"";
    }

    private static async Task SeedAsync(
        SqlServerWebApplicationFactory application,
        params object[] entities)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<SqlServerWebApplicationFactory> CreateApplicationAsync()
    {
        var application = new SqlServerWebApplicationFactory();
        await application.ApplyMigrationsAsync(TestContext.Current.CancellationToken);
        return application;
    }

    private sealed record TestIdentity(
        Guid ObjectId,
        string Email,
        string DisplayName,
        SystemRole Role)
    {
        public static TestIdentity Create(SystemRole role)
        {
            var suffix = Guid.NewGuid().ToString("N");
            return new TestIdentity(
                Guid.NewGuid(),
                $"{suffix}@example.test",
                $"User {suffix}",
                role);
        }
    }
}
