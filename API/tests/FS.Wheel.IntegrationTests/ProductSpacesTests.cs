using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Api.Contracts.Projects;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class ProductSpacesTests
{
    [Fact]
    public async Task SystemAdministratorCanCreateListRenameAndArchiveWithAudit()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var uniqueName = $"Payment Platform {Guid.NewGuid():N}";
        var expectedSlug = ProductSpaceNaming.CreateSlugBase(uniqueName);

        var created = await CreateProductSpaceAsync(
            client,
            admin,
            $"  {uniqueName.Replace(" ", "   ", StringComparison.Ordinal)}  ");
        var duplicateSlug = await CreateProductSpaceAsync(
            client,
            admin,
            uniqueName);
        Assert.Equal(uniqueName, created.Name);
        Assert.Equal(expectedSlug, created.Slug);
        Assert.Equal(expectedSlug + "-2", duplicateSlug.Slug);
        Assert.True(created.CanManage);

        using var listRequest = CreateRequest(HttpMethod.Get, "/api/v1/projects", admin);
        using var listResponse = await client.SendAsync(
            listRequest,
            TestContext.Current.CancellationToken);
        var list = await listResponse.Content
            .ReadFromJsonAsync<ProductSpaceCollectionResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.NotNull(list);
        Assert.True(list.CanCreate);
        Assert.Contains(list.Items, item => item.Id == created.Id);

        using var renameRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{created.Id:D}",
            admin,
            new UpdateProductSpaceRequest("Payments Core", IsArchived: null),
            created.ETag);
        using var renameResponse = await client.SendAsync(
            renameRequest,
            TestContext.Current.CancellationToken);
        var renamed = await renameResponse.Content.ReadFromJsonAsync<ProductSpaceResponse>(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, renameResponse.StatusCode);
        Assert.NotNull(renamed);
        Assert.Equal("Payments Core", renamed.Name);
        Assert.Equal(created.Slug, renamed.Slug);

        using var archiveRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{created.Id:D}",
            admin,
            new UpdateProductSpaceRequest(Name: null, IsArchived: true),
            renamed.ETag);
        using var archiveResponse = await client.SendAsync(
            archiveRequest,
            TestContext.Current.CancellationToken);
        var archived = await archiveResponse.Content.ReadFromJsonAsync<ProductSpaceResponse>(
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, archiveResponse.StatusCode);
        Assert.NotNull(archived);
        Assert.True(archived.IsArchived);

        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        var actions = await dbContext.AuditEvents
            .Where(audit => audit.ProductSpaceId == created.Id)
            .OrderBy(audit => audit.OccurredAtUtc)
            .Select(audit => audit.Action)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            ["project.created", "project.renamed", "project.archived"],
            actions);
    }

    [Fact]
    public async Task UserSeesOnlyProductSpacesWithAnActiveMembership()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var memberIdentity = TestIdentity.Create(SystemRole.User);
        var member = await GetCurrentUserAsync(client, memberIdentity);
        var accessible = CreateProductSpace("Accessible");
        var hidden = CreateProductSpace("Hidden");

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
            dbContext.AddRange(
                accessible,
                hidden,
                new ProjectMembership(
                    Guid.NewGuid(),
                    accessible.Id,
                    member.Id,
                    invitedEmail: null,
                    normalizedInvitedEmail: null,
                    ProjectMembershipRole.Member,
                    MembershipStatus.Active,
                    UtcNow));
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var listRequest = CreateRequest(
            HttpMethod.Get,
            "/api/v1/projects",
            memberIdentity);
        using var listResponse = await client.SendAsync(
            listRequest,
            TestContext.Current.CancellationToken);
        var list = await listResponse.Content
            .ReadFromJsonAsync<ProductSpaceCollectionResponse>(
                TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.NotNull(list);
        Assert.False(list.CanCreate);
        Assert.Contains(list.Items, item => item.Id == accessible.Id);
        Assert.DoesNotContain(list.Items, item => item.Id == hidden.Id);

        using var hiddenRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/projects/{hidden.Id:D}",
            memberIdentity);
        using var hiddenResponse = await client.SendAsync(
            hiddenRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hiddenResponse.StatusCode);
    }

    [Fact]
    public async Task ManagerOfProjectACannotModifyProjectB()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var managerIdentity = TestIdentity.Create(SystemRole.User);
        var manager = await GetCurrentUserAsync(client, managerIdentity);
        var projectA = CreateProductSpace("Managed A");
        var projectB = CreateProductSpace("Protected B");

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
            dbContext.AddRange(
                projectA,
                projectB,
                new ProjectMembership(
                    Guid.NewGuid(),
                    projectA.Id,
                    manager.Id,
                    invitedEmail: null,
                    normalizedInvitedEmail: null,
                    ProjectMembershipRole.Manager,
                    MembershipStatus.Active,
                    UtcNow));
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var request = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{projectB.Id:D}",
            managerIdentity,
            new UpdateProductSpaceRequest("Compromised", IsArchived: null),
            FormatETag(projectB.RowVersion));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var verificationScope = application.Services.CreateAsyncScope();
        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<WheelDbContext>();
        Assert.Equal(
            "Protected B",
            await verificationContext.ProductSpaces
                .Where(project => project.Id == projectB.Id)
                .Select(project => project.Name)
                .SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StaleETagReturnsConflictWithTheCurrentVersion()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var admin = TestIdentity.Create(SystemRole.SystemAdmin);
        var created = await CreateProductSpaceAsync(client, admin, "ETag Project");

        using var firstRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{created.Id:D}",
            admin,
            new UpdateProductSpaceRequest("ETag Project Updated", IsArchived: null),
            created.ETag);
        using var firstResponse = await client.SendAsync(
            firstRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        using var staleRequest = CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/projects/{created.Id:D}",
            admin,
            new UpdateProductSpaceRequest("Stale Update", IsArchived: null),
            created.ETag);
        using var staleResponse = await client.SendAsync(
            staleRequest,
            TestContext.Current.CancellationToken);
        using var problem = await JsonDocument.ParseAsync(
            await staleResponse.Content.ReadAsStreamAsync(
                TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        Assert.Equal(
            "project.concurrency_conflict",
            problem.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(
            problem.RootElement.GetProperty("currentETag").GetString()));
    }

    [Fact]
    public async Task RegularUserCannotCreateAProductSpace()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var user = TestIdentity.Create(SystemRole.User);
        using var request = CreateRequest(
            HttpMethod.Post,
            "/api/v1/projects",
            user,
            new CreateProductSpaceRequest("Forbidden Project"));

        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 8, 30, 12, 0, 0, TimeSpan.Zero);

    private static async Task<ProductSpaceResponse> CreateProductSpaceAsync(
        HttpClient client,
        TestIdentity identity,
        string name)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            "/api/v1/projects",
            identity,
            new CreateProductSpaceRequest(name));
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var productSpace = await response.Content.ReadFromJsonAsync<ProductSpaceResponse>(
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<ProductSpaceResponse>(productSpace);
    }

    private static async Task<CurrentUserResponse> GetCurrentUserAsync(
        HttpClient client,
        TestIdentity identity)
    {
        using var request = CreateRequest(HttpMethod.Get, "/api/v1/me", identity);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var user = await response.Content.ReadFromJsonAsync<CurrentUserResponse>(
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<CurrentUserResponse>(user);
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
        var suffix = Guid.NewGuid().ToString("N");
        return new ProductSpace(Guid.NewGuid(), name, suffix, UtcNow);
    }

    private static string FormatETag(byte[] rowVersion)
    {
        return $"\"{Convert.ToBase64String(rowVersion)}\"";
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
