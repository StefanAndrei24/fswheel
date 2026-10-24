using System.Globalization;
using System.Security.Claims;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Authentication;

public static class AuthenticationServiceCollectionExtensions
{
    public static IServiceCollection AddWheelAuthentication(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var development = configuration.GetSection("Authentication:Development")
            .Get<DevelopmentAuthenticationOptions>() ?? new();
        if (development.Enabled && !environment.IsDevelopment())
            throw new InvalidOperationException("Development authentication can only be enabled in the Development environment.");
        if (!Guid.TryParse(configuration["Authentication:AllowedTenantId"], out var tenantId))
            throw new InvalidOperationException("Authentication:AllowedTenantId must be configured as a GUID.");
        services.AddScoped<IPasswordService, AspNetPasswordService>();
        services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
        if (!development.Enabled && !(environment.IsEnvironment("Testing")
            && configuration.GetValue<bool>("Authentication:TestingBypassAntiforgery")))
            services.Configure<MvcOptions>(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
        services.Configure<MvcOptions>(options => options.Filters.Add<AccountExceptionFilter>());
        var scheme = development.Enabled ? WheelAuthenticationDefaults.DevelopmentScheme : WheelAuthenticationDefaults.CookieScheme;
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = scheme;
            options.DefaultChallengeScheme = scheme;
            options.DefaultForbidScheme = scheme;
        })
        .AddCookie(WheelAuthenticationDefaults.CookieScheme, options =>
        {
            options.Cookie.Name = "FSWheel.Account";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = environment.IsDevelopment() || environment.IsEnvironment("Testing")
                ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events = new CookieAuthenticationEvents
            {
                OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; },
                OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; },
                OnValidatePrincipal = async context =>
                {
                    var principal = context.Principal;
                    var accounts = context.HttpContext.RequestServices.GetRequiredService<IAccountService>();
                    var user = Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                        ? await accounts.FindAsync(id, context.HttpContext.RequestAborted) : null;
                    if (user is null || !user.IsActive || user.PasswordHash is null
                        || user.SecurityVersion.ToString(CultureInfo.InvariantCulture) != principal?.FindFirstValue("wheel:version"))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(WheelAuthenticationDefaults.CookieScheme);
                    }
                    else context.HttpContext.Items["WheelAccount"] = user;
                },
            };
        })
        .AddScheme<DevelopmentAuthenticationOptions, DevelopmentAuthenticationHandler>(WheelAuthenticationDefaults.DevelopmentScheme, options =>
        {
            options.Enabled = development.Enabled;
            options.TenantId = tenantId;
            options.DefaultUser = development.DefaultUser;
            options.Users = development.Users;
        });
        services.AddAuthorizationBuilder()
            .AddPolicy(WheelAuthenticationDefaults.SameTenantPolicy, policy => policy.RequireAuthenticatedUser()
                .RequireClaim(WheelClaimTypes.TenantId, tenantId.ToString("D")).RequireClaim(WheelClaimTypes.ObjectId))
            .AddPolicy(WheelAuthorizationPolicies.SystemAdministrator, policy => policy.RequireAuthenticatedUser()
                .RequireRole(SystemRole.SystemAdmin.ToString()))
            .AddPolicy(WheelAuthorizationPolicies.ProductSpaceReader, policy => policy.RequireAuthenticatedUser()
                .AddRequirements(ProductSpaceAccessRequirement.Read))
            .AddPolicy(WheelAuthorizationPolicies.ProductSpaceManager, policy => policy.RequireAuthenticatedUser()
                .AddRequirements(ProductSpaceAccessRequirement.Manage));
        services.AddScoped<IAuthorizationHandler, ProductSpaceAuthorizationHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        return services;
    }
}
