namespace TeamNest.Middleware;

/// <summary>
/// Custom middleware #2: adds security headers to every response.
///   X-Content-Type-Options: nosniff        → browser won't guess file types (blocks some XSS tricks)
///   X-Frame-Options: DENY                  → other sites can't show TeamNest in an iframe (clickjacking)
///   Referrer-Policy                        → don't leak full URLs to other sites
///   Permissions-Policy                     → page can't use camera, microphone or location
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        return _next(context);
    }
}
