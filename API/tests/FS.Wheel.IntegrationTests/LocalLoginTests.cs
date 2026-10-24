using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class LocalLoginTests
{
    [Fact]
    public async Task ManagerSignupCancelsPendingInvitationsAndExistingManagersCannotBeInvited()
    {
        await using var app = await CreateAsync();
        using var owner = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        var space = await PostObjectAsync(owner, "/api/v1/projects", new { name = "Manager invites " + Guid.NewGuid().ToString("N") });
        var path = $"/api/v1/projects/{space.GetProperty("id").GetGuid()}";
        var email = UniqueEmail();
        await PostObjectAsync(owner, path + "/members", new { email });
        using var manager = await RegisteredClientAsync(app, email, "Manager");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(path + "/members", new { email }, Token)).StatusCode);
        var invites = await manager.GetFromJsonAsync<JsonElement>("/api/v1/me/invitations", Token);
        Assert.Equal(0, invites.GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(path, Token)).StatusCode);
    }

    [Fact]
    public async Task PromotionRevokesAcceptedParticipationAndReactivationDoesNotRestoreOldSessions()
    {
        await using var app = await CreateAsync();
        using var admin = await AdminClientAsync(app);
        using var owner = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        var email = UniqueEmail();
        using var member = await RegisteredClientAsync(app, email, "Member");
        var profile = await member.GetFromJsonAsync<JsonElement>("/api/v1/me", Token);
        var id = profile.GetProperty("id").GetGuid();
        var project = await PostObjectAsync(owner, "/api/v1/projects", new { name = "Promote " + Guid.NewGuid().ToString("N") });
        var path = $"/api/v1/projects/{project.GetProperty("id").GetGuid()}";
        var invite = await PostObjectAsync(owner, path + "/members", new { email });
        await member.PostAsync($"/api/v1/me/invitations/{invite.GetProperty("id").GetGuid()}/accept", null, Token);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { role = "Manager" }, Token)).StatusCode);
        await LoginAsync(member, email, Password);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(path, Token)).StatusCode);
        await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { isActive = false }, Token);
        await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { isActive = true }, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
        await LoginAsync(member, email, Password);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentAcceptAndDeclineHaveOneSuccessfulTransition()
    {
        await using var app = await CreateAsync();
        using var owner = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        var email = UniqueEmail();
        using var member = await RegisteredClientAsync(app, email, "Member");
        using var secondSession = NewClient(app);
        await LoginAsync(secondSession, email, Password);
        var project = await PostObjectAsync(owner, "/api/v1/projects", new { name = "Race " + Guid.NewGuid().ToString("N") });
        var invite = await PostObjectAsync(owner, $"/api/v1/projects/{project.GetProperty("id").GetGuid()}/members", new { email });
        var path = $"/api/v1/me/invitations/{invite.GetProperty("id").GetGuid()}";
        var responses = await Task.WhenAll(member.PostAsync(path + "/accept", null, Token), secondSession.PostAsync(path + "/decline", null, Token));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task LoginIsRateLimitedAndWrongPasswordChangeDoesNotInvalidateSession()
    {
        await using var app = await CreateAsync();
        using var member = await RegisteredClientAsync(app, UniqueEmail(), "Member");
        Assert.Equal(HttpStatusCode.BadRequest, (await member.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "wrong-password", newPassword = "replacement-password" }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
        using var client = NewClient(app);
        await CsrfAsync(client);
        HttpStatusCode last = HttpStatusCode.OK;
        for (var attempt = 0; attempt < 11; attempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = UniqueEmail(), password = Password }, Token);
            last = response.StatusCode;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }
    private const string InitialPassword = "Initial-test-917!";
    private const string Password = "Accounts-test-918!";
    private const string AdminEmail = "admin-accounts@foundationsoft.com";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AdministratorBootstrapIsUniquePersistentAndRequiresPasswordChange()
    {
        await using var app = await CreateAsync();
        Guid id;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IAccountService>();
            var admin = (await accounts.ListAsync(Token)).Single(user => user.Role == "SystemAdmin");
            id = admin.Id;
            await accounts.ResetPasswordAsync(id, InitialPassword, Token);
            await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var otherScope = app.Services.CreateAsyncScope();
                await otherScope.ServiceProvider.GetRequiredService<IAccountService>().BootstrapAsync(AdminEmail, "Ignored-password-999!", Token);
            }));
            Assert.Single((await accounts.ListAsync(Token)), user => user.Role == "SystemAdmin");
        }
        using var client = NewClient(app);
        await LoginAsync(client, AdminEmail, InitialPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/projects", Token)).StatusCode);
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/v1/me", Token);
        Assert.True(profile.GetProperty("mustChangePassword").GetBoolean());
        using var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = InitialPassword, newPassword = Password }, Token);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me", Token)).StatusCode);
        await LoginAsync(client, AdminEmail, Password);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/users", Token)).StatusCode);
    }

    [Theory]
    [InlineData("outside@example.com", "Member")]
    [InlineData("someone@sub.foundationsoft.com", "Member")]
    [InlineData("someone@evilfoundationsoft.com", "Member")]
    [InlineData("someone@foundationsoft.com", "SystemAdmin")]
    public async Task RegistrationRejectsInvalidDomainAndAdministratorRole(string email, string role)
    {
        await using var app = await CreateAsync();
        using var client = NewClient(app);
        await CsrfAsync(client);
        var response = await RegisterAsync(client, email, role);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRegistrationCreatesExactlyOneEmailAccount()
    {
        await using var app = await CreateAsync();
        using var first = NewClient(app);
        using var second = NewClient(app);
        await CsrfAsync(first);
        await CsrfAsync(second);
        var email = UniqueEmail();
        var results = await Task.WhenAll(RegisterAsync(first, email, "Member"), RegisterAsync(second, email.ToUpperInvariant(), "Member"));
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task OwnerIsolationInvitationsAndDrawWorkWithRealCookieAccounts()
    {
        await using var app = await CreateAsync();
        using var manager = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        using var otherManager = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        var email = UniqueEmail();
        using var member = await RegisteredClientAsync(app, email, "Member");
        var project = await PostObjectAsync(manager, "/api/v1/projects", new { name = "Accounts " + Guid.NewGuid().ToString("N") });
        var projectId = project.GetProperty("id").GetGuid();
        var projectPath = $"/api/v1/projects/{projectId}";
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync(projectPath, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PostAsJsonAsync(projectPath + "/members", new { email = UniqueEmail() }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/v1/projects", new { name = "Forbidden project" }, Token)).StatusCode);
        var invitation = await PostObjectAsync(manager, projectPath + "/members", new { email });
        Assert.Equal("Pending", invitation.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(projectPath + "/rounds/current", Token)).StatusCode);
        var invitations = await member.GetFromJsonAsync<JsonElement>("/api/v1/me/invitations", Token);
        Assert.Equal(projectId, invitations[0].GetProperty("productSpaceId").GetGuid());
        Assert.False(string.IsNullOrEmpty(invitations[0].GetProperty("managerName").GetString()));
        var invitationId = invitation.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.PostAsync($"/api/v1/me/invitations/{invitationId}/accept", null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync($"/api/v1/me/invitations/{invitationId}/accept", null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync($"/api/v1/me/invitations/{invitationId}/accept", null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync(projectPath, Token)).StatusCode);
        var round = await PostObjectAsync(manager, projectPath + "/rounds", new { requiredLetter = "A", spinDurationMs = 1000 });
        var roundId = round.GetProperty("id").GetGuid();
        manager.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", round.GetProperty("eTag").GetString());
        round = await PostObjectAsync(manager, $"/api/v1/rounds/{roundId}/open", new { });
        manager.DefaultRequestHeaders.Remove("If-Match");
        Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/api/v1/rounds/{roundId}/submission", new { proposedName = "Atlas" }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.PutAsJsonAsync($"/api/v1/rounds/{roundId}/submission", new { proposedName = "Aurora" }, Token)).StatusCode);
        var snapshot = await manager.GetFromJsonAsync<JsonElement>($"/api/v1/rounds/{roundId}/state", Token);
        manager.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", snapshot.GetProperty("round").GetProperty("eTag").GetString());
        manager.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var spinning = await PostObjectAsync(manager, $"/api/v1/rounds/{roundId}/draw", new { });
        Assert.Equal("Spinning", spinning.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, spinning.GetProperty("winningName").ValueKind);
        await Task.Delay(1200, Token);
        var completed = await member.GetFromJsonAsync<JsonElement>($"/api/v1/rounds/{roundId}/state", Token);
        Assert.Equal("Completed", completed.GetProperty("round").GetProperty("status").GetString());
        Assert.True(completed.GetProperty("round").GetProperty("winningName").GetString() is "Atlas" or "Aurora");
    }

    [Fact]
    public async Task DeclineReinviteAndInvitationBeforeRegistrationRequireExplicitAcceptance()
    {
        await using var app = await CreateAsync();
        using var manager = await RegisteredClientAsync(app, UniqueEmail(), "Manager");
        var project = await PostObjectAsync(manager, "/api/v1/projects", new { name = "Invitations " + Guid.NewGuid().ToString("N") });
        var projectId = project.GetProperty("id").GetGuid();
        var email = UniqueEmail();
        var invite = await PostObjectAsync(manager, $"/api/v1/projects/{projectId}/members", new { email });
        using var member = await RegisteredClientAsync(app, email, "Member");
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/v1/projects/{projectId}", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync($"/api/v1/me/invitations/{invite.GetProperty("id").GetGuid()}/decline", null, Token)).StatusCode);
        var reinvite = await PostObjectAsync(manager, $"/api/v1/projects/{projectId}/members", new { email });
        var inviteId = reinvite.GetProperty("id").GetGuid();
        Assert.NotEqual(invite.GetProperty("id").GetGuid(), inviteId);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v1/projects/{projectId}/members/{inviteId}", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PostAsync($"/api/v1/me/invitations/{inviteId}/accept", null, Token)).StatusCode);
    }

    [Fact]
    public async Task ResetDeactivateAndRoleChangesInvalidateSessionsAndProtectAdministrator()
    {
        await using var app = await CreateAsync();
        using var admin = await AdminClientAsync(app);
        var email = UniqueEmail();
        using var member = await RegisteredClientAsync(app, email, "Member");
        var profile = await member.GetFromJsonAsync<JsonElement>("/api/v1/me", Token);
        var id = profile.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/v1/admin/users/{id}/reset-password", new { temporaryPassword = "Temporary-test-919!" }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
        await LoginAsync(member, email, "Temporary-test-919!");
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/v1/projects", Token)).StatusCode);
        await member.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "Temporary-test-919!", newPassword = Password }, Token);
        await LoginAsync(member, email, Password);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { role = "Manager" }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
        await LoginAsync(member, email, Password);
        await PostObjectAsync(member, "/api/v1/projects", new { name = "Owned " + Guid.NewGuid().ToString("N") });
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { role = "Member" }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync($"/api/v1/admin/users/{id}", new { isActive = false }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
        var root = await admin.GetFromJsonAsync<JsonElement>("/api/v1/me", Token);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PatchAsJsonAsync($"/api/v1/admin/users/{root.GetProperty("id").GetGuid()}", new { isActive = false }, Token)).StatusCode);
    }

    [Fact]
    public async Task LoginRequiresCsrfAndLogoutRemovesSession()
    {
        await using var app = await CreateAsync();
        using var client = NewClient(app);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/auth/login", new { email = AdminEmail, password = Password }, Token)).StatusCode);
        using var member = await RegisteredClientAsync(app, UniqueEmail(), "Member");
        Assert.Equal(HttpStatusCode.NoContent, (await member.PostAsync("/api/v1/auth/logout", null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Token)).StatusCode);
    }

    private static string UniqueEmail() => Guid.NewGuid().ToString("N") + "@foundationsoft.com";
    private static HttpClient NewClient(WebApplicationFactory<Program> app) => app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static async Task<HttpClient> RegisteredClientAsync(WebApplicationFactory<Program> app, string email, string role)
    {
        var client = NewClient(app);
        await CsrfAsync(client);
        var registered = await RegisterAsync(client, email, role);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        await LoginAsync(client, email, Password);
        return client;
    }
    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string role) =>
        client.PostAsJsonAsync("/api/v1/auth/register", new { displayName = "Account " + role, email, password = Password, role }, Token);
    private static async Task<HttpClient> AdminClientAsync(WebApplicationFactory<Program> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IAccountService>();
        var user = await accounts.AuthenticateAsync(AdminEmail, Password, Token) ?? await accounts.AuthenticateAsync(AdminEmail, InitialPassword, Token);
        var client = NewClient(app);
        await LoginAsync(client, AdminEmail, user!.MustChangePassword ? InitialPassword : Password);
        if (user.MustChangePassword)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = InitialPassword, newPassword = Password }, Token);
            response.EnsureSuccessStatusCode();
            await LoginAsync(client, AdminEmail, Password);
        }
        return client;
    }
    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        await CsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Token);
        response.EnsureSuccessStatusCode();
        await CsrfAsync(client);
    }
    private static async Task CsrfAsync(HttpClient client)
    {
        var response = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf", Token);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", response.GetProperty("token").GetString());
    }
    private static async Task<JsonElement> PostObjectAsync(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body, Token);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Token));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }
    private static async Task<WebApplicationFactory<Program>> CreateAsync()
    {
        await using var sql = new SqlServerWebApplicationFactory();
        await sql.ApplyMigrationsAsync(Token);
        var application = new AccountsApplication(sql.ConnectionString);
        await using var scope = application.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAccountService>().BootstrapAsync(AdminEmail, InitialPassword, Token);
        return application;
    }
    private sealed class AccountsApplication(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Wheel", connectionString);
            builder.UseSetting("Authentication:AllowedTenantId", SqlServerWebApplicationFactory.AllowedTenantId);
            builder.UseSetting("Authentication:Development:Enabled", "false");
        }
    }
}
