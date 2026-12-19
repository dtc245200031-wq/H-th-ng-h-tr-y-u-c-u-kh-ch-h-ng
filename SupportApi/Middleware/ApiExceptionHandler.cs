using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SupportShared.Messaging;

namespace SupportApi.Middleware;

public sealed class ApiExceptionHandler(
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not MessageBrokerUnavailableException)
            return false;

        logger.LogError(exception, "The request could not be published to RabbitMQ.");
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Message broker unavailable",
            Detail = "The database change was saved, but a RabbitMQ message could not be published. Check RabbitMQ and retry the operation; a created ticket can be requeued.",
            Instance = httpContext.Request.Path
        }, cancellationToken);
        return true;
    }
}
