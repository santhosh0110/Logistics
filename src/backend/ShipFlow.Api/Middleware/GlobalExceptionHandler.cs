using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        ProblemDetails problem;
        if (exception is ShipFlowException domainEx)
        {
            _logger.LogWarning(domainEx, "Domain exception {ErrorCode} on {Path}", domainEx.ErrorCode, httpContext.Request.Path);
            problem = new ProblemDetails
            {
                Type = $"https://shipflow.io/errors/{domainEx.ErrorCode.ToLowerInvariant().Replace('_', '-')}",
                Title = domainEx.ErrorCode,
                Status = domainEx.HttpStatusCode,
                Detail = domainEx.Message
            };
            problem.Extensions["errorCode"] = domainEx.ErrorCode;
        }
        else if (exception is ValidationException validationEx)
        {
            problem = new ProblemDetails
            {
                Type = "https://shipflow.io/errors/validation-error",
                Title = "Validation Error",
                Status = StatusCodes.Status400BadRequest,
                Detail = "One or more validation errors occurred."
            };
            problem.Extensions["errorCode"] = "VALIDATION_ERROR";
            problem.Extensions["errors"] = validationEx.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        }
        else
        {
            _logger.LogError(exception, "Unhandled exception on {Path}", httpContext.Request.Path);
            problem = new ProblemDetails
            {
                Type = "https://shipflow.io/errors/internal-server-error",
                Title = "Internal Server Error",
                Status = StatusCodes.Status500InternalServerError,
                Detail = "An unexpected error occurred."
            };
            problem.Extensions["errorCode"] = "INTERNAL_SERVER_ERROR";
        }

        problem.Extensions["traceId"] = traceId;
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
