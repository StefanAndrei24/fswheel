using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts.History;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Api.Contracts.Rounds;
using FS.Wheel.Api.Contracts.Submissions;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class RoundStateAndHistoryTests
{
    [Fact]
    public async Task StateSnapshotIsVersionedAndContainsOnlyTheActorsProposal()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var identity = TestIdentity.Create(SystemRole.User);
        var actor = await GetCurrentUserAsync(client, identity);
        var now = UtcNow;
        var project = new ProductSpace(
            Guid.NewGuid(),
            "State contract",
            Guid.NewGuid().ToString("N"),
            now);
        var otherUser = CreateUser("other");
        var round = new ReleaseRound(
            Guid.NewGuid(),
            project.Id,
            1,
            'A',
            "Name the release",
            5000,
            null,
            now);
        round.Open(now.AddSeconds(1));
        var ownSubmission = new Submission(
            Guid.NewGuid(),
            round.Id,
            actor.Id,
            "Atlas",
            "ATLAS",
            now.AddSeconds(2));
        var otherSubmission = new Submission(
            Guid.NewGuid(),
            round.Id,
            otherUser.Id,
            "Aurora",
            "AURORA",
            now.AddSeconds(2));
        await SeedAsync(
            application,
            project,
            otherUser,
            round,
            new ProjectMembership(
                Guid.NewGuid(), project.Id, actor.Id, null, null,
                ProjectMembershipRole.Member, MembershipStatus.Active, now),
            new ProjectMembership(
                Guid.NewGuid(), project.Id, otherUser.Id, null, null,
                ProjectMembershipRole.Member, MembershipStatus.Active, now),
            ownSubmission,
            otherSubmission);

        using var stateRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{round.Id:D}/state",
            identity);
        using var stateResponse = await client.SendAsync(
            stateRequest,
            TestContext.Current.CancellationToken);
        var stateJson = await stateResponse.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        var state = JsonSerializer.Deserialize<RoundStateResponse>(
            stateJson,
            WebJsonOptions);

        Assert.Equal(HttpStatusCode.OK, stateResponse.StatusCode);
        Assert.NotNull(state);
        Assert.Equal(2, state.CandidateCount);
        Assert.Equal(2, state.SubmittedCount);
        Assert.Equal(2, state.EligibleCount);
        Assert.Equal("Atlas", state.OwnSubmission!.ProposedName);
        Assert.True(state.CanSubmit);
        Assert.False(state.CanManage);
        Assert.False(state.CanDraw);
        Assert.Equal(state.Round.StateVersion, state.StateVersion);
        Assert.DoesNotContain("Aurora", stateJson, StringComparison.Ordinal);
        Assert.DoesNotContain("selectedSubmissionId", stateJson, StringComparison.OrdinalIgnoreCase);
        var initialVersion = state.StateVersion;

        using var updateRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity,
            new UpsertSubmissionRequest("Aster", ownSubmission.Id));
        using var updateResponse = await client.SendAsync(
            updateRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var refreshedRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{round.Id:D}/state",
            identity);
        using var refreshedResponse = await client.SendAsync(
            refreshedRequest,
            TestContext.Current.CancellationToken);
        var refreshed = await refreshedResponse.Content
            .ReadFromJsonAsync<RoundStateResponse>(
                WebJsonOptions,
                TestContext.Current.CancellationToken);
        Assert.True(refreshed!.StateVersion > initialVersion);
        Assert.Equal("Aster", refreshed.OwnSubmission!.ProposedName);
    }

    [Fact]
    public async Task HistoryIsPaginatedPrivateAndDocumentedByOpenApi()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = new ProductSpace(
            Guid.NewGuid(),
            "History contract",
            Guid.NewGuid().ToString("N"),
            UtcNow);
        await SeedAsync(application, project);
        await SeedCompletedRoundAsync(application, project.Id, 1, 'A', "Atlas", "Aurora");
        await SeedCompletedRoundAsync(application, project.Id, 2, 'B', "Borealis", "Bluebird");

        using var firstRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/history?page=1&pageSize=1",
            admin);
        using var firstResponse = await client.SendAsync(
            firstRequest,
            TestContext.Current.CancellationToken);
        var firstJson = await firstResponse.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        var first = JsonSerializer.Deserialize<ProjectHistoryResponse>(
            firstJson,
            WebJsonOptions);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(2, first!.TotalCount);
        Assert.Equal(2, first.TotalPages);
        Assert.Equal(2, first.Items.Single().Sequence);
        Assert.Equal("Borealis", first.Items.Single().WinningName);
        Assert.DoesNotContain("Bluebird", firstJson, StringComparison.Ordinal);
        Assert.DoesNotContain("selectedSubmissionId", firstJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("candidateSetHash", firstJson, StringComparison.OrdinalIgnoreCase);

        using var secondRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/history?page=2&pageSize=1",
            admin);
        using var secondResponse = await client.SendAsync(
            secondRequest,
            TestContext.Current.CancellationToken);
        var second = await secondResponse.Content
            .ReadFromJsonAsync<ProjectHistoryResponse>(
                WebJsonOptions,
                TestContext.Current.CancellationToken);
        Assert.Equal(1, second!.Items.Single().Sequence);
        Assert.Equal("Atlas", second.Items.Single().WinningName);

        using var openApiResponse = await client.GetAsync(
            "/openapi/v1.json",
            TestContext.Current.CancellationToken);
        var openApi = await openApiResponse.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        Assert.Contains("/api/v1/projects/{projectId}/history", openApi, StringComparison.Ordinal);
        Assert.Contains("RoundStateResponse", openApi, StringComparison.Ordinal);
        Assert.DoesNotContain("selectedSubmissionId", openApi, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static async Task SeedCompletedRoundAsync(
        SqlServerWebApplicationFactory application,
        Guid projectId,
        int sequence,
        char letter,
        string winner,
        string nonWinner)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var firstUser = CreateUser($"winner-{sequence}");
        var secondUser = CreateUser($"other-{sequence}");
        var round = new ReleaseRound(
            Guid.NewGuid(), projectId, sequence, letter, null, 1000, null,
            UtcNow.AddMinutes(sequence));
        round.Open(UtcNow.AddMinutes(sequence).AddSeconds(1));
        db.AddRange(firstUser, secondUser, round);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var selected = new Submission(
            Guid.NewGuid(), round.Id, firstUser.Id, winner, winner.ToUpperInvariant(),
            UtcNow.AddMinutes(sequence).AddSeconds(2));
        var other = new Submission(
            Guid.NewGuid(), round.Id, secondUser.Id, nonWinner, nonWinner.ToUpperInvariant(),
            UtcNow.AddMinutes(sequence).AddSeconds(2));
        db.AddRange(selected, other);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var started = UtcNow.AddMinutes(sequence).AddSeconds(3);
        round.StartDraw(selected.Id, started);
        round.CompleteDraw(started.AddSeconds(1));
        db.DrawAudits.Add(new DrawAudit(
            round.Id, 2, "test-v1", new string('A', 64), 0, started));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static User CreateUser(string prefix)
    {
        var id = Guid.NewGuid();
        var email = $"{prefix}-{id:N}@example.test";
        return new User(
            id,
            Guid.Parse(SqlServerWebApplicationFactory.AllowedTenantId),
            Guid.NewGuid(),
            email,
            email.ToUpperInvariant(),
            prefix,
            SystemRole.User,
            UtcNow);
    }

    private static async Task<CurrentUserResponse> GetCurrentUserAsync(
        HttpClient client,
        TestIdentity identity)
    {
        using var request = CreateRequest(HttpMethod.Get, "/api/v1/me", identity);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        return (await response.Content.ReadFromJsonAsync<CurrentUserResponse>(
            TestContext.Current.CancellationToken))!;
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        TestIdentity identity,
        object? content = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(TestAuthenticationHandler.TenantHeader, SqlServerWebApplicationFactory.AllowedTenantId);
        request.Headers.Add(TestAuthenticationHandler.ObjectHeader, identity.ObjectId.ToString("D"));
        request.Headers.Add(TestAuthenticationHandler.EmailHeader, identity.Email);
        request.Headers.Add(TestAuthenticationHandler.DisplayNameHeader, identity.DisplayName);
        request.Headers.Add(TestAuthenticationHandler.RoleHeader, identity.Role.ToString());
        if (content is not null)
        {
            request.Content = JsonContent.Create(content);
        }
        return request;
    }

    private static async Task SeedAsync(
        SqlServerWebApplicationFactory application,
        params object[] entities)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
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
