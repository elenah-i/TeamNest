using System.Diagnostics;
using System.Security.Claims;

namespace TeamNest.Middleware;

/// <summary>
/// Custom middleware #1: measures how long every request takes.
///   - Adds an "X-Response-Time" header to every response (see it in the browser's Network tab).
///   - Logs each page or AJAX request, and logs a warning for requests slower than 1 second.
/// It is the first middleware in Program.cs, so it times everything after it.
/// </summary>
public class RequestTimingMiddleware
{
    private const long SlowRequestMs = 1000;

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTimingMiddleware> _logger;

    public RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        // Headers must be set before the response starts being sent
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Response-Time"] = $"{stopwatch.ElapsedMilliseconds} ms";
            return Task.CompletedTask;
        });

        try
        {
            await _next(context);   // run the rest of the pipeline
        }
        finally
        {
            stopwatch.Stop();
            var elapsed = stopwatch.ElapsedMilliseconds;
            var path = context.Request.Path.Value ?? "/";
            var user = context.User.FindFirstValue(ClaimTypes.Email) ?? "anonymous";

            if (elapsed >= SlowRequestMs)
            {
                _logger.LogWarning("Slow request: {Method} {Path} took {Elapsed} ms (status {Status}, user {User})",
                    context.Request.Method, path, elapsed, context.Response.StatusCode, user);
            }
            else if (!Path.HasExtension(path))   // skip noisy static files like .css and .js
            {
                _logger.LogInformation("{Method} {Path} -> {Status} in {Elapsed} ms (user {User})",
                    context.Request.Method, path, context.Response.StatusCode, elapsed, user);
            }
        }
    }
}
