using System.Diagnostics.CodeAnalysis;
using NightPlanner.Api.Infrastructure.Observability;

namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Setup of uniform error responses.</summary>
internal static class ErrorHandling
{
    /// <summary>The request has no valid token.</summary>
    public const string UnauthenticatedCode = "unauthenticated";

    /// <summary>The user does not have the required rights.</summary>
    public const string ForbiddenCode = "forbidden";

    /// <summary>Adds the correlation ID and the missing codes to every problem response.</summary>
    /// <param name="context">Problem response to complete.</param>
    private static void Customize(ProblemDetailsContext context)
    {
        IDictionary<string, object?> extensions = context.ProblemDetails.Extensions;
        extensions["traceId"] = CorrelationId.Get(context.HttpContext);
        string? code = context.ProblemDetails.Status switch
        {
            StatusCodes.Status401Unauthorized => UnauthenticatedCode,
            StatusCodes.Status403Forbidden => ForbiddenCode,
            _ => null,
        };
        if(TryAddCode(code))
        {
            context.ProblemDetails.Type = DomainExceptionHandler.ToType(code).ToString();
        }

        bool TryAddCode([NotNullWhen(true)] string? value)
        {
            return value is not null && extensions.TryAdd(DomainExceptionHandler.CodeExtension, value);
        }
    }

    /// <summary>Registers the services for error responses.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = Customize;
        });
        services.AddExceptionHandler<DomainExceptionHandler>();
        return services;
    }

    /// <summary>Adds the error handling to the request pipeline.</summary>
    /// <param name="app">Request pipeline to add to.</param>
    /// <returns>The same pipeline, so that calls can be chained.</returns>
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}