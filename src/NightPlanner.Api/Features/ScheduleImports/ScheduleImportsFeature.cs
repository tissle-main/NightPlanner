using NightPlanner.Api.Features.ScheduleImports.Run;
using NightPlanner.Api.Features.ScheduleImports.Submit;
using NightPlanner.Api.Features.ScheduleImports.Validate;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.ScheduleImports;

internal static class ScheduleImportsFeature
{
    public static IServiceCollection AddScheduleImports(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ImportOptions>(configuration.GetSection(ImportOptions.SectionName));
        services.AddScoped<ValidateScheduleImportHandler>();
        services.AddScoped<ImportFileStore>();
        services.AddScoped<ArchiveStore>();
        services.AddKeyedScoped<IJobHandler, ScheduleImportHandler>(JobTypes.ScheduleImport);
        return services;
    }
    public static IEndpointRouteBuilder MapScheduleImportsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapValidateScheduleImport();
        app.MapSubmitScheduleImport();
        return app;
    }
}