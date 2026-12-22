using System.Diagnostics.CodeAnalysis;
using NightPlanner.Api.Infrastructure.Observability;

namespace NightPlanner.Api.Infrastructure.Errors;

internal static class ErrorHandling
{
    public const string UnauthenticatedCode = "unauthenticated";
    public const string ForbiddenCode = "forbidden";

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

    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = Customize;
        });
        services.AddExceptionHandler<DomainExceptionHandler>();
        return services;
    }
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}