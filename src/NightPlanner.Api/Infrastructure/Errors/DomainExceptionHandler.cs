using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Turns a <see cref="DomainException"/> into ProblemDetails with its machine-readable code.</summary>
/// <remarks>Other exceptions are left to the default handler, which answers 500 without details.</remarks>
internal sealed partial class DomainExceptionHandler(
    IProblemDetailsService thisProblemDetailsService,
    ILogger<DomainExceptionHandler> thisLogger
) : IExceptionHandler
{
    #region Static
    public const string CodeExtension = "code";
    public const string TypeBaseUri = "https://errors.nightplanner.example/";

    [LoggerMessage(Level = LogLevel.Information, Message = "Request rejected by domain rule {Code} ({Kind})")]
    private static partial void LogRejected(ILogger logger, string code, DomainErrorKind kind);

    public static int ToStatusCode(DomainErrorKind kind)
    {
        return kind switch
        {
            DomainErrorKind.Validation => StatusCodes.Status422UnprocessableEntity,
            DomainErrorKind.Conflict => StatusCodes.Status409Conflict,
            DomainErrorKind.NotFound => StatusCodes.Status404NotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown domain error kind."),
        };
    }
    public static string ToTitle(DomainErrorKind kind)
    {
        return kind switch
        {
            DomainErrorKind.Validation => "The request violates a domain rule",
            DomainErrorKind.Conflict => "The request conflicts with the current state",
            DomainErrorKind.NotFound => "The referenced entity was not found",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown domain error kind."),
        };
    }
    /// <summary>Builds the problem type from the code, for example dependency_cycle becomes .../dependency-cycle.</summary>
    public static Uri ToType(string code)
    {
        return new Uri(TypeBaseUri + code.Replace('_', '-'));
    }
    #endregion

    #region IExceptionHandler
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if(exception is not DomainException domainException)
        {
            return false;
        }
        LogRejected(thisLogger, domainException.Code, domainException.Kind);
        int statusCode = ToStatusCode(domainException.Kind);
        httpContext.Response.StatusCode = statusCode;
        ProblemDetails problem = new()
        {
            Type = ToType(domainException.Code).ToString(),
            Title = ToTitle(domainException.Kind),
            Status = statusCode,
            Detail = domainException.Message,
            Extensions =
            {
                [CodeExtension] = domainException.Code,
            },
        };
        ProblemDetailsContext context = new()
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        };
        return await thisProblemDetailsService.TryWriteAsync(context);
    }
    #endregion
}