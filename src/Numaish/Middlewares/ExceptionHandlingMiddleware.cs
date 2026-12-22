using System.Text.Json;

namespace Numaish.Middlewares;

public sealed class ExceptionHandlingMiddleware
{
    private const string HandledErrorKey = "Numaish.HandledError";

    private const string ContentSecurityPolicyValue =
        "default-src 'self'; " +
        "script-src 'self'; " +
        "style-src 'self' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data:; " +
        "connect-src 'self'; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "object-src 'none'";

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            ApplySecurityHeaders(context.Response.Headers);
            return Task.CompletedTask;
        });

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var traceId = context.TraceIdentifier;
            _logger.LogError(
                ex,
                "Unhandled exception for {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method,
                context.Request.Path.Value,
                traceId);

            if (context.Response.HasStarted || context.Items.ContainsKey(HandledErrorKey))
            {
                throw;
            }

            context.Items[HandledErrorKey] = true;
            context.Response.Clear();
            ApplySecurityHeaders(context.Response.Headers);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;

            if (IsAjaxOrJsonRequest(context.Request))
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                var payload = JsonSerializer.Serialize(new
                {
                    error = "An unexpected error occurred.",
                    traceId
                });
                await context.Response.WriteAsync(payload);
                return;
            }

            var originalPath = context.Request.Path;
            var originalQuery = context.Request.QueryString;

            try
            {
                context.Request.Path = "/error/500";
                context.Request.QueryString = QueryString.Empty;
                await _next(context);
            }
            catch (Exception fallbackEx)
            {
                _logger.LogError(
                    fallbackEx,
                    "Failed to render /error/500 for TraceId {TraceId}",
                    traceId);

                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    ApplySecurityHeaders(context.Response.Headers);
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "text/plain; charset=utf-8";
                    await context.Response.WriteAsync("An unexpected error occurred.");
                }
            }
            finally
            {
                context.Request.Path = originalPath;
                context.Request.QueryString = originalQuery;
            }
        }
    }

    private static void ApplySecurityHeaders(IHeaderDictionary headers)
    {
        headers["Content-Security-Policy"] = ContentSecurityPolicyValue;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["X-Frame-Options"] = "DENY";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    }

    private static bool IsAjaxOrJsonRequest(HttpRequest request)
    {
        if (string.Equals(
                request.Headers["X-Requested-With"],
                "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var accept = request.Headers.Accept.ToString();
        return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase);
    }
}
