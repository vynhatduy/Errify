using System.Net.Mime;
using Errify.AIIntegration.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Errify.Api.Infrastructure;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string DomainErrorType = "https://tools.ietf.org/html/rfc9110#section-15.5.21";
    private const string ConflictErrorType = "https://tools.ietf.org/html/rfc9110#section-15.5.10";
    private const string TooManyRequestsErrorType = "https://tools.ietf.org/html/rfc6585#section-4";
    private const string InternalServerErrorType = "https://tools.ietf.org/html/rfc9110#section-15.6.1";

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<GlobalExceptionHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(problemDetailsService);
        ArgumentNullException.ThrowIfNull(logger);

        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        string correlationId = CorrelationIdResolver.Resolve(httpContext);
        ProblemDetails problemDetails = CreateProblemDetails(httpContext, exception, correlationId);

        httpContext.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.Headers[CorrelationIdResolver.HeaderName] = correlationId;

        var problemDetailsContext = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        };

        if (!await _problemDetailsService.TryWriteAsync(problemDetailsContext))
        {
            await httpContext.Response.WriteAsJsonAsync(
                problemDetails,
                options: null,
                contentType: MediaTypeNames.Application.ProblemJson,
                cancellationToken: cancellationToken);
        }

        return true;
    }

    private ProblemDetails CreateProblemDetails(
        HttpContext httpContext,
        Exception exception,
        string correlationId)
    {
        if (exception is AiUsageLimitExceededException usageException)
        {
            _logger.LogInformation(
                "AI usage blocked {ErrorCode} (CorrelationId: {CorrelationId})",
                usageException.Error.Code,
                correlationId);

            if (usageException.RetryAfter is TimeSpan retryAfter)
            {
                httpContext.Response.Headers.RetryAfter =
                    Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            ProblemDetails usageProblem = BuildProblemDetails(
                StatusCodes.Status429TooManyRequests,
                TooManyRequestsErrorType,
                "AI Usage Limit Exceeded",
                usageException.Error.Message,
                httpContext,
                correlationId);

            usageProblem.Extensions["errorCode"] = usageException.Error.Code;
            return usageProblem;
        }

        if (exception is DomainException domainException)
        {
            _logger.LogWarning(
                domainException,
                "Domain rule violation {ErrorCode} (CorrelationId: {CorrelationId}): {Message}",
                domainException.Error.Code,
                correlationId,
                domainException.Message);

            string detail = string.IsNullOrWhiteSpace(domainException.Error.Message)
                ? "A domain rule was violated."
                : domainException.Error.Message;

            ProblemDetails domainProblem = BuildProblemDetails(
                StatusCodes.Status422UnprocessableEntity,
                DomainErrorType,
                "Domain Rule Violation",
                detail,
                httpContext,
                correlationId);

            domainProblem.Extensions["errorCode"] = domainException.Error.Code;
            return domainProblem;
        }

        if (exception is ConcurrencyConflictException concurrencyException)
        {
            _logger.LogWarning(
                concurrencyException,
                "Concurrency conflict occurred (CorrelationId: {CorrelationId})",
                correlationId);

            ProblemDetails conflictProblem = BuildProblemDetails(
                StatusCodes.Status409Conflict,
                ConflictErrorType,
                "Concurrency Conflict",
                "The operation conflicted with a concurrent update. Please retry.",
                httpContext,
                correlationId);

            conflictProblem.Extensions["errorCode"] = "Concurrency.Conflict";
            return conflictProblem;
        }

        _logger.LogError(
            exception,
            "Unhandled exception occurred (CorrelationId: {CorrelationId})",
            correlationId);

        return BuildProblemDetails(
            StatusCodes.Status500InternalServerError,
            InternalServerErrorType,
            "Internal Server Error",
            "An unexpected error occurred. Please try again later.",
            httpContext,
            correlationId);
    }

    private static ProblemDetails BuildProblemDetails(
        int statusCode,
        string type,
        string title,
        string detail,
        HttpContext httpContext,
        string correlationId)
    {
        var problemDetails = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path.Value
        };

        problemDetails.Extensions["correlationId"] = correlationId;
        return problemDetails;
    }
}
