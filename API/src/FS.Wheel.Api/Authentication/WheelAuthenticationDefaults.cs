namespace FS.Wheel.Api.Authentication;

public static class WheelAuthenticationDefaults
{
    public const string DevelopmentScheme = "WheelDevelopment";
    public const string RejectScheme = "WheelReject";
    public const string CookieScheme = "WheelSession";
    public const string SameTenantPolicy = "SameTenant";
    public const string DevelopmentUserHeader = "X-Development-User";
}
