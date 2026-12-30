using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Converts domain exceptions to problem responses.</summary>
/// <param name="thisProblemDetailsService">Writes the problem responses.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class DomainExceptionHandler(
    IProblemDetailsService thisProblemDetailsService,
    ILogger<DomainExceptionHandler> thisLogger
) : IExceptionHandler
{
    #region Static
    /// <summary>Name of the field with the machine-readable code.</summary>
    public const string CodeExtension = "code";

    /// <summary>Beginning of the addresses that identify problem types.</summary>
    public const string TypeBaseUri = "https://errors.nightplanner.example/";

    /// <summary>Logs a request rejected by the domain.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <param name="kind">Kind of the error.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Request rejected by domain rule {Code} ({Kind})")]
    private static partial void LogRejected(ILogger logger, string code, DomainErrorKind kind);

    /// <summary>Returns the HTTP status for the kind of error.</summary>
    /// <param name="kind">Kind of the error.</param>
    /// <returns>The HTTP status for the kind of error.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind of error is unknown.</exception>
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

    /// <summary>Returns the title for the kind of error.</summary>
    /// <param name="kind">Kind of the error.</param>
    /// <returns>The title for the kind of error.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind of error is unknown.</exception>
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

    /// <summary>Returns the problem type for a code.</summary>
    /// <param name="code">Machine-readable code of the error.</param>
    /// <returns>The problem type for a code.</returns>
    public static Uri ToType(string code)
    {
        return new Uri(TypeBaseUri + code.Replace('_', '-'));
    }
    #endregion

    #region IExceptionHandler
    /// <inheritdoc />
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