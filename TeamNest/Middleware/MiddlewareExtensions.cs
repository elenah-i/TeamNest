namespace TeamNest.Middleware;

/// <summary>Lets Program.cs write app.UseRequestTiming() instead of app.UseMiddleware&lt;RequestTimingMiddleware&gt;().</summary>
public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestTimingMiddleware>();

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();

    public static IApplicationBuilder UseSuspendedWorkspaceCheck(this IApplicationBuilder app) =>
        app.UseMiddleware<SuspendedWorkspaceMiddleware>();
}
