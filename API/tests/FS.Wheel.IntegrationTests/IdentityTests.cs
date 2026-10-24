using System.Net;
using System.Net.Http.Json;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Core.Domain;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class IdentityTests
{
    [Fact]
    public async Task SameObjectIdWithChangedEmailKeepsTheSameUser()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        var objectId = Guid.NewGuid();

        var firstProfile = await GetCurrentUserAsync(
            client,
            objectId,
            "first@example.test");
        var updatedProfile = await GetCurrentUserAsync(
            client,
            objectId,
            "changed@example.test");

        Assert.Equal(firstProfile.Id, updatedProfile.Id);
        Assert.Equal("changed@example.test", updatedProfile.Email);
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
        Assert.Equal(
            1,
            await dbContext.Users.CountAsync(
                user => user.EntraObjectId == objectId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FirstLoginLeavesInvitationsPendingUntilExplicitAcceptance()
    {
        await using var application = await CreateApplicationAsync();
        var productSpace = new ProductSpace(
            Guid.NewGuid(),
            "Invitations",
            Guid.NewGuid().ToString("N"),
            UtcNow);
        var invitation = new ProjectMembership(
            Guid.NewGuid(),
            productSpace.Id,
            userId: null,
            "Invite@Example.Test",
            "INVITE@EXAMPLE.TEST",
            ProjectMembershipRole.Member,
            MembershipStatus.Pending,
            UtcNow);
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WheelDbContext>();
            dbContext.AddRange(productSpace, invitation);
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var client = application.CreateClient();
        var profile = await GetCurrentUserAsync(
            client,
            Guid.NewGuid(),
            " invite@example.test ");

        await using var verificationScope = application.Services.CreateAsyncScope();
        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<WheelDbContext>();
        var associatedMembership = await verificationContext.ProjectMemberships
            .SingleAsync(
                membership => membership.Id == invitation.Id,
                TestContext.Current.CancellationToken);
        Assert.Equal(MembershipStatus.Pending, associatedMembership.Status);
        Assert.Null(associatedMembership.UserId);
    }

    [Fact]
    public async Task WrongTenantIsForbidden()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        using var request = CreateIdentityRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "user@example.test");

        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UnauthenticatedUserReceivesUnauthorized()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/me",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void DevelopmentAuthenticationCannotStartInProduction()
    {
        using var application = new ProductionDevelopmentAuthWebApplicationFactory();

        var exception = Assert.ThrowsAny<Exception>(() => application.CreateClient());

        Assert.Contains(
            "Development authentication can only be enabled in the Development environment.",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 8, 30, 12, 0, 0, TimeSpan.Zero);

    private static async Task<CurrentUserResponse> GetCurrentUserAsync(
        HttpClient client,
        Guid objectId,
        string email)
    {
        using var request = CreateIdentityRequest(
            Guid.Parse(SqlServerWebApplicationFactory.AllowedTenantId),
            objectId,
            email);
        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
        var profile = await response.Content.ReadFromJsonAsync<CurrentUserResponse>(
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<CurrentUserResponse>(profile);
    }

    private static HttpRequestMessage CreateIdentityRequest(
        Guid tenantId,
        Guid objectId,
        string email)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        request.Headers.Add(TestAuthenticationHandler.TenantHeader, tenantId.ToString("D"));
        request.Headers.Add(TestAuthenticationHandler.ObjectHeader, objectId.ToString("D"));
        request.Headers.Add(TestAuthenticationHandler.EmailHeader, email);
        request.Headers.Add(TestAuthenticationHandler.DisplayNameHeader, "Identity Test User");
        return request;
    }

    private static async Task<SqlServerWebApplicationFactory> CreateApplicationAsync()
    {
        var application = new SqlServerWebApplicationFactory();
        await application.ApplyMigrationsAsync(TestContext.Current.CancellationToken);
        return application;
    }

    private sealed class ProductionDevelopmentAuthWebApplicationFactory
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting(
                "ConnectionStrings:Wheel",
                "Server=(localdb)\\MSSQLLocalDB;Database=FSWheel_ProductionGuard;"
                + "Integrated Security=True;TrustServerCertificate=True;ConnectRetryCount=0");
            builder.UseSetting(
                "Authentication:AllowedTenantId",
                SqlServerWebApplicationFactory.AllowedTenantId);
            builder.UseSetting("Authentication:Development:Enabled", "true");
        }
    }
}
