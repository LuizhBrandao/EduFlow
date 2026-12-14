using System.Diagnostics;

namespace EduFlow.Api.Infrastructure;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(HeaderName, out var incoming) &&
                            !string.IsNullOrWhiteSpace(incoming) &&
                            incoming.ToString().Length <= 64
            ? incoming.ToString().Trim()
            : Guid.NewGuid().ToString("N");

        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        var scopeState = new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = Activity.Current?.TraceId.ToString() ?? correlationId
        };

        using (logger.BeginScope(scopeState))
        {
            bool isHealthProbe = context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
            if (!isHealthProbe)
            {
                logger.LogInformation("Requisição iniciada {Method} {Path}", context.Request.Method, context.Request.Path);
            }

            await next(context);

            if (!isHealthProbe)
            {
                logger.LogInformation("Requisição concluída {Method} {Path} -> {StatusCode}",
                    context.Request.Method,
                    context.Request.Path,
                    context.Response.StatusCode);
            }
        }
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";

            // Aplica CSP protetiva preservando compatibilidade com Swagger/ReDoc e Tailwind Play CDN do portal
            if (!context.Request.Path.StartsWithSegments("/swagger") &&
                !context.Request.Path.StartsWithSegments("/redoc"))
            {
                headers["Content-Security-Policy"] =
                    "default-src 'self'; script-src 'self' https://cdn.tailwindcss.com; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            }

            return Task.CompletedTask;
        });

        await next(context);
    }
}
