using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Api.Contracts.Submissions;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class SubmissionsTests
{
    [Fact]
    public async Task MemberCanCreateEditDeleteAndReplaceOwnSubmission()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var identity = TestIdentity.Create(SystemRole.User);
        var user = await GetCurrentUserAsync(client, identity);
        var project = CreateProductSpace("Submission lifecycle");
        var round = CreateOpenRound(project.Id, 'A');
        var membership = CreateMembership(project.Id, user.Id);
        await SeedAsync(application, project, round, membership);

        var created = await PutSubmissionAsync(
            client,
            identity,
            round.Id,
            "  Aurora   Prime  ");
        Assert.Equal("Aurora Prime", created.ProposedName);

        var updated = await PutSubmissionAsync(
            client,
            identity,
            round.Id,
            "Atlas",
            created.Id);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Atlas", updated.ProposedName);

        using var deleteRequest = CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity);
        using var deleteResponse = await client.SendAsync(
            deleteRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var replacement = await PutSubmissionAsync(
            client,
            identity,
            round.Id,
            "Aquila");
        Assert.NotEqual(created.Id, replacement.Id);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var submissions = await dbContext.Submissions
            .Where(submission => submission.RoundId == round.Id)
            .OrderBy(submission => submission.CreatedAtUtc)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, submissions.Count);
        Assert.NotNull(submissions[0].DeletedAtUtc);
        Assert.Null(submissions[1].DeletedAtUtc);
        var actions = await dbContext.AuditEvents
            .Where(audit => audit.RoundId == round.Id)
            .Select(audit => audit.Action)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains("submission.created", actions);
        Assert.Contains("submission.updated", actions);
        Assert.Contains("submission.deleted", actions);
    }

    [Fact]
    public async Task NormalizedReleaseNameIsUniqueWithinTheRound()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var firstIdentity = TestIdentity.Create(SystemRole.User);
        var secondIdentity = TestIdentity.Create(SystemRole.User);
        var firstUser = await GetCurrentUserAsync(client, firstIdentity);
        var secondUser = await GetCurrentUserAsync(client, secondIdentity);
        var project = CreateProductSpace("Unique names");
        var round = CreateOpenRound(project.Id, 'A');
        await SeedAsync(
            application,
            project,
            round,
            CreateMembership(project.Id, firstUser.Id),
            CreateMembership(project.Id, secondUser.Id));
        await PutSubmissionAsync(client, firstIdentity, round.Id, "Aurora Prime");

        using var duplicateRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            secondIdentity,
            new UpsertSubmissionRequest("  aurora   prime "));
        using var duplicateResponse = await client.SendAsync(
            duplicateRequest,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(
            "submission.duplicate_name",
            await ReadProblemCodeAsync(duplicateResponse));
    }

    [Fact]
    public async Task ConcurrentSubmitsCreateExactlyOneActiveSubmissionPerUser()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var identity = TestIdentity.Create(SystemRole.User);
        var user = await GetCurrentUserAsync(client, identity);
        var project = CreateProductSpace("Concurrent submission");
        var round = CreateOpenRound(project.Id, 'A');
        await SeedAsync(
            application,
            project,
            round,
            CreateMembership(project.Id, user.Id));
        using var firstRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity,
            new UpsertSubmissionRequest("Aurora"));
        using var secondRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity,
            new UpsertSubmissionRequest("Atlas"));

        var responses = await Task.WhenAll(
            client.SendAsync(firstRequest, TestContext.Current.CancellationToken),
            client.SendAsync(secondRequest, TestContext.Current.CancellationToken));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];

        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        var conflict = responses.Single(
            response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("submission.duplicate_user", await ReadProblemCodeAsync(conflict));
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.Submissions.CountAsync(
                submission => submission.RoundId == round.Id
                    && submission.UserId == user.Id
                    && submission.DeletedAtUtc == null,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EditingAndDeletingAreRejectedAfterTheRoundLocks()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var identity = TestIdentity.Create(SystemRole.User);
        var user = await GetCurrentUserAsync(client, identity);
        var project = CreateProductSpace("Locked submission");
        var round = CreateOpenRound(project.Id, 'A');
        round.Lock(UtcNow.AddMinutes(1));
        var submission = new Submission(
            Guid.NewGuid(),
            round.Id,
            user.Id,
            "Aurora",
            "AURORA",
            UtcNow);
        await SeedAsync(
            application,
            project,
            round,
            CreateMembership(project.Id, user.Id),
            submission);

        using var editRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity,
            new UpsertSubmissionRequest("Atlas", submission.Id));
        using var editResponse = await client.SendAsync(
            editRequest,
            TestContext.Current.CancellationToken);
        using var deleteRequest = CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity);
        using var deleteResponse = await client.SendAsync(
            deleteRequest,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, editResponse.StatusCode);
        Assert.Equal("round.invalid_state", await ReadProblemCodeAsync(editResponse));
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);
        Assert.Equal("round.invalid_state", await ReadProblemCodeAsync(deleteResponse));
    }

    [Fact]
    public async Task OwnStateAndParticipationNeverExposeOtherProposalTexts()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var firstIdentity = TestIdentity.Create(SystemRole.User);
        var secondIdentity = TestIdentity.Create(SystemRole.User);
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var firstUser = await GetCurrentUserAsync(client, firstIdentity);
        var secondUser = await GetCurrentUserAsync(client, secondIdentity);
        var project = CreateProductSpace("Private proposals");
        var round = CreateOpenRound(project.Id, 'A');
        await SeedAsync(
            application,
            project,
            round,
            CreateMembership(project.Id, firstUser.Id),
            CreateMembership(project.Id, secondUser.Id),
            new Submission(
                Guid.NewGuid(),
                round.Id,
                firstUser.Id,
                "Aurora Secret",
                "AURORA SECRET",
                UtcNow),
            new Submission(
                Guid.NewGuid(),
                round.Id,
                secondUser.Id,
                "Atlas Hidden",
                "ATLAS HIDDEN",
                UtcNow));

        using var ownRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{round.Id:D}/submission",
            firstIdentity);
        using var ownResponse = await client.SendAsync(
            ownRequest,
            TestContext.Current.CancellationToken);
        var ownJson = await ownResponse.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        Assert.Contains("Aurora Secret", ownJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Atlas Hidden", ownJson, StringComparison.Ordinal);

        using var participationRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/rounds/{round.Id:D}/participation",
            admin);
        using var participationResponse = await client.SendAsync(
            participationRequest,
            TestContext.Current.CancellationToken);
        var participationJson = await participationResponse.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, participationResponse.StatusCode);
        Assert.DoesNotContain("Aurora Secret", participationJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Atlas Hidden", participationJson, StringComparison.Ordinal);
        Assert.DoesNotContain("proposedName", participationJson, StringComparison.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(participationJson);
        Assert.Equal(2, document.RootElement.GetProperty("candidateCount").GetInt32());
        Assert.Equal(2, document.RootElement.GetProperty("participants").GetArrayLength());
    }

    [Fact]
    public async Task InvalidRequiredLetterUsesStableValidationCode()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var identity = TestIdentity.Create(SystemRole.User);
        var user = await GetCurrentUserAsync(client, identity);
        var project = CreateProductSpace("Required letter");
        var round = CreateOpenRound(project.Id, 'B');
        await SeedAsync(
            application,
            project,
            round,
            CreateMembership(project.Id, user.Id));

        using var request = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{round.Id:D}/submission",
            identity,
            new UpsertSubmissionRequest("Aurora"));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("submission.invalid_letter", await ReadProblemCodeAsync(response));
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    private static async Task<SubmissionResponse> PutSubmissionAsync(
        HttpClient client,
        TestIdentity identity,
        Guid roundId,
        string name,
        Guid? existingSubmissionId = null)
    {
        using var request = CreateRequest(
            HttpMethod.Put,
            $"/api/v1/rounds/{roundId:D}/submission",
            identity,
            new UpsertSubmissionRequest(name, existingSubmissionId));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var submission = await response.Content.ReadFromJsonAsync<SubmissionResponse>(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<SubmissionResponse>(submission);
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
        object? content = null)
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

    private static ReleaseRound CreateOpenRound(Guid projectId, char letter)
    {
        var round = new ReleaseRound(
            Guid.NewGuid(),
            projectId,
            1,
            letter,
            "Name the release",
            ReleaseRound.DefaultSpinDurationMs,
            null,
            UtcNow);
        round.Open(UtcNow.AddSeconds(1));
        return round;
    }

    private static ProjectMembership CreateMembership(Guid projectId, Guid userId)
    {
        return new ProjectMembership(
            Guid.NewGuid(),
            projectId,
            userId,
            invitedEmail: null,
            normalizedInvitedEmail: null,
            ProjectMembershipRole.Member,
            MembershipStatus.Active,
            UtcNow);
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
