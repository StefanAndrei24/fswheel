using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Api.Contracts.Memberships;
using FS.Wheel.Api.Contracts.Projects;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class ProjectMembershipsTests
{
    [Fact]
    public async Task AdministratorCanManageMembershipLifecycleWithoutDeletingHistory()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Membership lifecycle");
        await SeedAsync(application, project);
        var email = $"Invite.{Guid.NewGuid():N}@FoundationSoft.com";

        var invitation = await AddMembershipAsync(
            client,
            admin,
            project.Id,
            email,
            "Member");
        Assert.Equal("Pending", invitation.Status);
        Assert.Equal("Member", invitation.Role);

        using var listRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{project.Id:D}/members",
            admin);
        using var listResponse = await client.SendAsync(
            listRequest,
            TestContext.Current.CancellationToken);
        var list = await listResponse.Content
            .ReadFromJsonAsync<ProjectMembershipCollectionResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.Contains(list!.Items, membership => membership.Id == invitation.Id);

        using var roleRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{project.Id:D}/members/{invitation.Id:D}",
            admin,
            new UpdateProjectMembershipRequest("Manager"));
        using var roleResponse = await client.SendAsync(
            roleRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, roleResponse.StatusCode);

        using var revokeRequest = CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/projects/{project.Id:D}/members/{invitation.Id:D}",
            admin);
        using var revokeResponse = await client.SendAsync(
            revokeRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);

        var replacement = await AddMembershipAsync(
            client,
            admin,
            project.Id,
            email.ToLowerInvariant(),
            "Member");
        Assert.NotEqual(invitation.Id, replacement.Id);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var historical = await dbContext.ProjectMemberships.SingleAsync(
            membership => membership.Id == invitation.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(MembershipStatus.Revoked, historical.Status);
        var auditActions = await dbContext.AuditEvents
            .Where(audit => audit.ProductSpaceId == project.Id)
            .Select(audit => audit.Action)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains("membership.added", auditActions);

        Assert.Contains("membership.revoked", auditActions);
    }

    [Fact]
    public async Task DuplicateInvitationEmailIsRejectedCaseInsensitively()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Duplicate invitation");
        await SeedAsync(application, project);
        var suffix = Guid.NewGuid().ToString("N");
        var email = $"Duplicate.{suffix}@FoundationSoft.com";
        await AddMembershipAsync(client, admin, project.Id, email, "Member");

        using var duplicateRequest = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{project.Id:D}/members",
            admin,
            new AddProjectMembershipRequest(email.ToLowerInvariant(), "Member"));
        using var duplicateResponse = await client.SendAsync(
            duplicateRequest,
            TestContext.Current.CancellationToken);
        using var problem = await JsonDocument.ParseAsync(
            await duplicateResponse.Content.ReadAsStreamAsync(
                TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(
            "membership.duplicate",
            problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PendingInvitationRequiresAcceptanceAfterFirstLogin()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Claim invitation");
        await SeedAsync(application, project);
        var member = TestIdentity.Create(SystemRole.User);
        var invitation = await AddMembershipAsync(
            client,
            admin,
            project.Id,
            member.Email.ToUpperInvariant(),
            "Member");
        Assert.Equal("Pending", invitation.Status);

        var profile = await GetCurrentUserAsync(client, member);
        using (var acceptRequest = CreateRequest(HttpMethod.Post,
            $"/api/v1/me/invitations/{invitation.Id:D}/accept", member))
        using (var accepted = await client.SendAsync(acceptRequest, TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        }

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
            var claimed = await dbContext.ProjectMemberships.SingleAsync(
                membership => membership.Id == invitation.Id,
                TestContext.Current.CancellationToken);
            Assert.Equal(MembershipStatus.Active, claimed.Status);
            Assert.Equal(profile.Id, claimed.UserId);
        }

        using var projectsRequest = CreateRequest(
            HttpMethod.Get,
            "/api/v1/projects",
            member);
        using var projectsResponse = await client.SendAsync(
            projectsRequest,
            TestContext.Current.CancellationToken);
        var projects = await projectsResponse.Content
            .ReadFromJsonAsync<ProductSpaceCollectionResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, projectsResponse.StatusCode);
        Assert.Contains(projects!.Items, item => item.Id == project.Id);
    }

    [Fact]
    public async Task ManagerCannotAccessOrModifyMembershipsFromAnotherProject()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var managerIdentity = TestIdentity.Create(SystemRole.User);
        var manager = await GetCurrentUserAsync(client, managerIdentity);
        var projectA = CreateProductSpace("Managed membership A");
        var projectB = CreateProductSpace("Protected membership B");
        var foreignEmail = $"foreign.{Guid.NewGuid():N}@foundationsoft.com";
        var foreignMembership = new ProjectMembership(
            Guid.NewGuid(),
            projectB.Id,
            userId: null,
            foreignEmail,
            foreignEmail.ToUpperInvariant(),
            ProjectMembershipRole.Member,
            MembershipStatus.Pending,
            UtcNow);
        var managerMembership = new ProjectMembership(
            Guid.NewGuid(),
            projectA.Id,
            manager.Id,
            invitedEmail: null,
            normalizedInvitedEmail: null,
            ProjectMembershipRole.Manager,
            MembershipStatus.Active,
            UtcNow);
        await SeedAsync(
            application,
            projectA,
            projectB,
            managerMembership,
            foreignMembership);

        using var listRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{projectB.Id:D}/members",
            managerIdentity);
        using var listResponse = await client.SendAsync(
            listRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);

        using var mismatchedRequest = CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/projects/{projectA.Id:D}/members/{foreignMembership.Id:D}",
            managerIdentity);
        using var mismatchedResponse = await client.SendAsync(
            mismatchedRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, mismatchedResponse.StatusCode);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            MembershipStatus.Pending,
            await dbContext.ProjectMemberships
                .Where(membership => membership.Id == foreignMembership.Id)
                .Select(membership => membership.Status)
                .SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ProjectEndpointCannotGrantSystemAdministratorRole()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var project = CreateProductSpace("Invalid role");
        await SeedAsync(application, project);

        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{project.Id:D}/members",
            admin,
            new AddProjectMembershipRequest(
                $"role.{Guid.NewGuid():N}@foundationsoft.com",
                "SystemAdmin"));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        using var problem = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(
                TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "membership.invalid_role",
            problem.RootElement.GetProperty("code").GetString());
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 9, 0, 0, TimeSpan.Zero);

    private static async Task<ProjectMembershipResponse> AddMembershipAsync(
        HttpClient client,
        TestIdentity actor,
        Guid projectId,
        string email,
        string role)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/projects/{projectId:D}/members",
            actor,
            new AddProjectMembershipRequest(email, role));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var membership = await response.Content
            .ReadFromJsonAsync<ProjectMembershipResponse>(
                TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<ProjectMembershipResponse>(membership);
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
                $"{suffix}@foundationsoft.com",
                $"User {suffix}",
                role);
        }
    }
}
