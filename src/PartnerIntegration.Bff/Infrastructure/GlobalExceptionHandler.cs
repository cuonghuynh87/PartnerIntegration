using System.Net;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PartnerIntegration.Bff.Services;

namespace PartnerIntegration.Bff.Infrastructure;

/// <summary>
/// Centralized exception handling using the .NET 8 <see cref="IExceptionHandler"/> abstraction.
/// Produces consistent RFC-7807 ProblemDetails responses and maps well-known exceptions
/// to appropriate HTTP status codes. Unexpected exceptions are returned as 500 without
/// leaking internal details.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = MapException(exception);

        _logger.LogError(
            exception,
            "Unhandled exception ({StatusCode}) for {Method} {Path}: {Message}",
            statusCode, httpContext.Request.Method, httpContext.Request.Path, exception.Message);

        var problem = new ProblemDetails
        {
            Status = (int)statusCode,
            Title = title,
            Type = $"https://httpstatuses.io/{(int)statusCode}",
            Instance = httpContext.Request.Path
        };

        // Only surface exception detail outside of Production.
        if (!_environment.IsProduction())
        {
            problem.Detail = exception.Message;
        }

        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = (int)statusCode;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

        return true; // handled
    }

    private static (HttpStatusCode statusCode, string title) MapException(Exception exception) => exception switch
    {
        TimeoutException => (HttpStatusCode.GatewayTimeout, "The upstream partner verification service timed out."),
        PartnerVerificationException => (HttpStatusCode.BadGateway, "Partner verification failed."),
        OperationCanceledException => (HttpStatusCode.RequestTimeout, "The request was cancelled or timed out."),
        _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred.")
    };
}
