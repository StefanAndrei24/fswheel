using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FS.Wheel.Api.Contracts;
using FS.Wheel.Api.Contracts.Development;
using Xunit;

namespace FS.Wheel.IntegrationTests;

public sealed class ApiFoundationTests
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpointsAreAvailable(string path)
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task BaselineMigrationIsAppliedToSqlServer()
    {
        await using var application = await CreateApplicationAsync();

        var appliedMigrations = await application.GetAppliedMigrationsAsync(
            TestContext.Current.CancellationToken);

        Assert.Contains(
            appliedMigrations,
            migration => migration.EndsWith("_Baseline", StringComparison.Ordinal));
    }

    [Fact]
    public async Task VersionEndpointReturnsThePublicApiVersion()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        var version = await client.GetFromJsonAsync<ApiVersionResponse>(
            "/api/v1/version",
            TestContext.Current.CancellationToken);

        Assert.NotNull(version);
        Assert.Equal("1.0", version.ApiVersion);
        Assert.NotEmpty(version.ApplicationVersion);
    }

    [Fact]
    public async Task DevelopmentHubNegotiatesWebSockets()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        using var response = await client.PostAsync(
            "/hubs/development/negotiate?negotiateVersion=1",
            content: null,
            TestContext.Current.CancellationToken);
        await using var content = await response.Content.ReadAsStreamAsync(
            TestContext.Current.CancellationToken);
        using var negotiate = await JsonDocument.ParseAsync(
            content,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            negotiate.RootElement.GetProperty("availableTransports").EnumerateArray(),
            transport => transport.GetProperty("transport").GetString() == "WebSockets");
    }

    [Fact]
    public async Task DevelopmentProbeEndpointPublishesTheSeparateProbeContract()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/development/realtime/publish",
            new PublishRealtimeProbeRequest("integration-probe"),
            TestContext.Current.CancellationToken);
        var probe = await response.Content.ReadFromJsonAsync<RealtimeProbeEvent>(
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(probe);
        Assert.NotEqual(Guid.Empty, probe.EventId);
        Assert.Equal("integration-probe", probe.Message);
    }

    [Fact]
    public async Task ResponsesIncludeACorrelationId()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();
        const string correlationId = "foundation-test";
        client.DefaultRequestHeaders.Add("X-Correlation-ID", correlationId);

        using var response = await client.GetAsync(
            "/api/v1/version",
            TestContext.Current.CancellationToken);

        Assert.Equal(correlationId, response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task UnknownRoutesReturnTheCommonProblemDetailsContract()
    {
        await using var application = await CreateApplicationAsync();
        using var client = application.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/unknown",
            TestContext.Current.CancellationToken);
        await using var content = await response.Content.ReadAsStreamAsync(
            TestContext.Current.CancellationToken);
        using var problem = await JsonDocument.ParseAsync(
            content,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("error.http", problem.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(
            problem.RootElement.GetProperty("traceId").GetString()));
    }

    private static async Task<SqlServerWebApplicationFactory> CreateApplicationAsync()
    {
        var application = new SqlServerWebApplicationFactory();
        await application.ApplyMigrationsAsync(TestContext.Current.CancellationToken);
        return application;
    }
}
