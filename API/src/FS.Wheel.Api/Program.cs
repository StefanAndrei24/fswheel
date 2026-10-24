using System.Diagnostics;
using System.Reflection;
using System.Threading.RateLimiting;
using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Contracts;
using FS.Wheel.Api.Contracts.Development;
using FS.Wheel.Api.Draws;
using FS.Wheel.Api.Middleware;
using FS.Wheel.Api.Realtime;
using FS.Wheel.Infrastructure.DependencyInjection;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllersWithViews();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});
builder.Services.AddWheelAuthentication(
    builder.Configuration,
    builder.Environment);
builder.Services.AddCors(options =>
{
    options.AddPolicy(
        DevelopmentRealtimeContract.CorsPolicyName,
        policy => policy
            .SetIsOriginAllowed(origin =>
                Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)))
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var wheelConnectionString = builder.Configuration.GetConnectionString("Wheel");
if (string.IsNullOrWhiteSpace(wheelConnectionString))
{
    throw new InvalidOperationException(
        "Connection string 'Wheel' is required. Configure ConnectionStrings__Wheel locally.");
}

builder.Services.AddInfrastructure(wheelConnectionString);
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<AdministratorBootstrap>();
}
builder.Services.AddHostedService<DrawCompletionWorker>();
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<WheelDbContext>(
        name: "database",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"]);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions.TryAdd(
            "code",
            context.HttpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError
                ? "error.unexpected"
                : "error.http");
        context.ProblemDetails.Extensions.TryAdd(
            "traceId",
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
    };
});
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod
        | HttpLoggingFields.RequestPath
        | HttpLoggingFields.ResponseStatusCode
        | HttpLoggingFields.Duration;
});

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseHttpLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.MapOpenApi();
}

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.UseCors(DevelopmentRealtimeContract.CorsPolicyName);
}

app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Items["WheelAccount"] is FS.Wheel.Core.Domain.User { MustChangePassword: true }
        && context.Request.Path.StartsWithSegments("/api")
        && context.Request.Path != "/api/v1/me"
        && context.Request.Path != "/api/v1/auth/csrf"
        && context.Request.Path != "/api/v1/auth/change-password"
        && context.Request.Path != "/api/v1/auth/logout")
    {
        await Results.Problem(statusCode: 403, title: "Change your password before continuing.",
            extensions: new Dictionary<string, object?> { ["code"] = "account.password_change_required" }).ExecuteAsync(context);
        return;
    }
    await next(context);
});
app.UseAuthorization();
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.MapFallbackToFile("index.html");

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.MapGet(
        "/api/v1/version",
        () => Results.Ok(new ApiVersionResponse(
            "1.0",
            Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown")))
    .WithName("GetApiVersion")
    .WithTags("System");

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.MapHub<DevelopmentRealtimeHub>(DevelopmentRealtimeContract.HubPath);
    app.MapPost(
            DevelopmentRealtimeContract.PublishPath,
            async (
                PublishRealtimeProbeRequest request,
                IHubContext<DevelopmentRealtimeHub, IDevelopmentRealtimeClient> hub,
                TimeProvider timeProvider) =>
            {
                var probe = new RealtimeProbeEvent(
                    Guid.NewGuid(),
                    request.Message,
                    timeProvider.GetUtcNow());

                await hub.Clients.All.RealtimeProbe(probe);
                return TypedResults.Ok(probe);
            })
        .WithName("PublishDevelopmentRealtimeProbe")
        .WithTags("Development");
}

app.Run();

public partial class Program;
