namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Registers and enables the error pipeline: every error leaves the API as ProblemDetails (RFC 9457).</summary>
internal static class ErrorHandling
{
    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<DomainExceptionHandler>();
        return services;
    }
    /// <summary>Adds the exception handler and the status code pages; call it first, so they wrap the rest of the pipeline.</summary>
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}