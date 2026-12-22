using NightPlanner.Api.Features.ScheduleImports.Validate;

namespace NightPlanner.Api.Features.ScheduleImports;

internal static class ScheduleImportsFeature
{
    public static IServiceCollection AddScheduleImports(this IServiceCollection services)
    {
        services.AddScoped<ValidateScheduleImportHandler>();
        return services;
    }
    public static IEndpointRouteBuilder MapScheduleImportsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapValidateScheduleImport();
        return app;
    }
}