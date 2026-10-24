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

public sealed class DrawsTests
{
    private static readonly JsonSerializerOptions WebJsonOptions =
        new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task DrawRequiresAtLeastTwoActiveProposals(int candidateCount)
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var setup = await CreateRoundAsync(application, client, candidateCount);
        using var request = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            Guid.NewGuid().ToString("N"));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "draw.insufficient_candidates",
            await ReadProblemCodeAsync(response));
    }

    [Fact]
    public async Task SameIdempotencyKeyReplaysOnePersistentDraw()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var setup = await CreateRoundAsync(application, client, 2);
        var key = Guid.NewGuid().ToString("N");

        using var firstRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            key);
        using var firstResponse = await client.SendAsync(
            firstRequest,
            TestContext.Current.CancellationToken);
        var first = await ReadRoundAsync(firstResponse);
        using var retryRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            key);
        using var retryResponse = await client.SendAsync(
            retryRequest,
            TestContext.Current.CancellationToken);
        var retry = await ReadRoundAsync(retryResponse);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);
        Assert.Equal("true", retryResponse.Headers.GetValues("Idempotency-Replayed").Single());
        Assert.Equal("Spinning", first.Status);
        Assert.Null(first.WinningName);
        Assert.Equal(2, first.CandidateCount);
        Assert.Equal(first.StartedAtUtc, retry.StartedAtUtc);
        Assert.Equal(first.ETag, retry.ETag);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.DrawAudits.CountAsync(
                audit => audit.RoundId == setup.Round.Id,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            1,
            await dbContext.IdempotencyRecords.CountAsync(
                record => record.Key == key,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DifferentConcurrentKeysProduceOneWinnerAndOneConflict()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var setup = await CreateRoundAsync(application, client, 2);
        using var firstRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            Guid.NewGuid().ToString("N"));
        using var secondRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            Guid.NewGuid().ToString("N"));

        var responses = await Task.WhenAll(
            client.SendAsync(firstRequest, TestContext.Current.CancellationToken),
            client.SendAsync(secondRequest, TestContext.Current.CancellationToken));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];

        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(
            responses,
            response => response.StatusCode == HttpStatusCode.Conflict);
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.DrawAudits.CountAsync(
                audit => audit.RoundId == setup.Round.Id,
                TestContext.Current.CancellationToken));
        var selectedId = await dbContext.ReleaseRounds
            .Where(round => round.Id == setup.Round.Id)
            .Select(round => round.SelectedSubmissionId)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(selectedId);
    }

    [Fact]
    public async Task ConcurrentSameKeyReturnsTheSamePersistentDraw()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var setup = await CreateRoundAsync(application, client, 2);
        var key = Guid.NewGuid().ToString("N");
        using var firstRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            key);
        using var secondRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            setup.Round.ETag,
            key);

        var responses = await Task.WhenAll(
            client.SendAsync(firstRequest, TestContext.Current.CancellationToken),
            client.SendAsync(secondRequest, TestContext.Current.CancellationToken));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];
        var first = await ReadRoundAsync(firstResponse);
        var second = await ReadRoundAsync(secondResponse);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(first.ETag, second.ETag);
        Assert.Equal(first.StartedAtUtc, second.StartedAtUtc);
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.DrawAudits.CountAsync(
                audit => audit.RoundId == setup.Round.Id,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StaleVersionAndWrongRoleCannotStartDraw()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var setup = await CreateRoundAsync(application, client, 2);
        var member = TestIdentity.Create(SystemRole.User);
        var memberUser = await GetCurrentUserAsync(client, member);
        await SeedAsync(
            application,
            new ProjectMembership(
                Guid.NewGuid(),
                setup.ProjectId,
                memberUser.Id,
                invitedEmail: null,
                normalizedInvitedEmail: null,
                ProjectMembershipRole.Member,
                MembershipStatus.Active,
                UtcNow));
        using var memberRequest = CreateDrawRequest(
            setup.Round.Id,
            member,
            setup.Round.ETag,
            Guid.NewGuid().ToString("N"));
        using var memberResponse = await client.SendAsync(
            memberRequest,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, memberResponse.StatusCode);

        var staleBytes = new byte[8];
        using var staleRequest = CreateDrawRequest(
            setup.Round.Id,
            setup.Admin,
            $"\"{Convert.ToBase64String(staleBytes)}\"",
            Guid.NewGuid().ToString("N"));
        using var staleResponse = await client.SendAsync(
            staleRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        Assert.Equal("round.concurrency_conflict", await ReadProblemCodeAsync(staleResponse));
    }

    [Fact]
    public async Task StateReadCompletesExpiredSpinAndRevealsOnlyPersistentWinner()
    {
        Guid roundId;
        TestIdentity admin;
        string firstCandidate;
        string secondCandidate;
        await using (var firstApplication = await CreateApplicationAsync())
        {
            using var client = firstApplication.CreateClient();
            var setup = await CreateRoundAsync(firstApplication, client, 2);
            roundId = setup.Round.Id;
            admin = setup.Admin;
            firstCandidate = setup.CandidateNames[0];
            secondCandidate = setup.CandidateNames[1];
            using var request = CreateDrawRequest(
                roundId,
                admin,
                setup.Round.ETag,
                Guid.NewGuid().ToString("N"));
            using var response = await client.SendAsync(
                request,
                TestContext.Current.CancellationToken);
            var spinningJson = await response.Content.ReadAsStringAsync(
                TestContext.Current.CancellationToken);
            var spinning = JsonSerializer.Deserialize<ReleaseRoundResponse>(
                spinningJson,
                WebJsonOptions);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Spinning", spinning!.Status);
            Assert.Null(spinning.WinningName);
            Assert.DoesNotContain(firstCandidate, spinningJson, StringComparison.Ordinal);
            Assert.DoesNotContain(secondCandidate, spinningJson, StringComparison.Ordinal);
        }

        await Task.Delay(1200, TestContext.Current.CancellationToken);

        await using var restartedApplication = await CreateApplicationAsync();
        using var restartedClient = restartedApplication.CreateClient();
        using var stateRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{roundId:D}/state",
            admin);
        using var stateResponse = await restartedClient.SendAsync(
            stateRequest,
            TestContext.Current.CancellationToken);
        var completed = await ReadRoundAsync(stateResponse);
        using var refreshRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{roundId:D}/state",
            admin);
        using var refreshResponse = await restartedClient.SendAsync(
            refreshRequest,
            TestContext.Current.CancellationToken);
        var refreshed = await ReadRoundAsync(refreshResponse);

        Assert.Equal("Completed", completed.Status);
        Assert.Contains(completed.WinningName, new[] { firstCandidate, secondCandidate });
        Assert.Equal(completed.WinningName, refreshed.WinningName);
        Assert.Equal(completed.CompletedAtUtc, refreshed.CompletedAtUtc);
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static async Task<DrawSetup> CreateRoundAsync(
        SqlServerWebApplicationFactory application,
        HttpClient client,
        int candidateCount)
    {
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var adminUser = await GetCurrentUserAsync(client, admin);
        var secondIdentity = TestIdentity.Create(SystemRole.User);
        var secondUser = await GetCurrentUserAsync(client, secondIdentity);
        var project = new ProductSpace(
            Guid.NewGuid(),
            $"Draw {Guid.NewGuid():N}",
            Guid.NewGuid().ToString("N"),
            UtcNow);
        var round = new ReleaseRound(
            Guid.NewGuid(),
            project.Id,
            1,
            'A',
            "Draw a release name",
            ReleaseRound.MinimumSpinDurationMs,
            null,
            UtcNow);
        round.Open(UtcNow.AddMinutes(1));
        var names = new[] { "Aurora", "Atlas" };
        var entities = new List<object> { project, round,
            new ProjectMembership(Guid.NewGuid(), project.Id, adminUser.Id, null, null, ProjectMembershipRole.Manager, MembershipStatus.Active, UtcNow),
            new ProjectMembership(Guid.NewGuid(), project.Id, secondUser.Id, null, null, ProjectMembershipRole.Member, MembershipStatus.Active, UtcNow) };
        if (candidateCount >= 1)
        {
            entities.Add(new Submission(
                Guid.NewGuid(),
                round.Id,
                adminUser.Id,
                names[0],
                names[0].ToUpperInvariant(),
                UtcNow.AddMinutes(2)));
        }
        if (candidateCount >= 2)
        {
            entities.Add(new Submission(
                Guid.NewGuid(),
                round.Id,
                secondUser.Id,
                names[1],
                names[1].ToUpperInvariant(),
                UtcNow.AddMinutes(2)));
        }
        await SeedAsync(application, entities.ToArray());
        using var stateRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{round.Id:D}/state",
            admin);
        using var stateResponse = await client.SendAsync(
            stateRequest,
            TestContext.Current.CancellationToken);
        var current = await ReadRoundAsync(stateResponse);
        return new DrawSetup(admin, project.Id, current, names);
    }

    private static HttpRequestMessage CreateDrawRequest(
        Guid roundId,
        TestIdentity identity,
        string etag,
        string idempotencyKey)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/rounds/{roundId:D}/draw",
            identity,
            etag);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return request;
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        TestIdentity identity,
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
        return request;
    }

    private static async Task<ReleaseRoundResponse> ReadRoundAsync(
        HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("round", out _))
        {
            var state = JsonSerializer.Deserialize<RoundStateResponse>(
                json,
                WebJsonOptions);
            return Assert.IsType<RoundStateResponse>(state).Round;
        }

        var round = JsonSerializer.Deserialize<ReleaseRoundResponse>(
            json,
            WebJsonOptions);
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
        return Assert.IsType<CurrentUserResponse>(profile);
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

    private sealed record DrawSetup(
        TestIdentity Admin,
        Guid ProjectId,
        ReleaseRoundResponse Round,
        string[] CandidateNames);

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
