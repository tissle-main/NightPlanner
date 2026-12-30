using NightPlanner.Api.Features.ScheduleImports.Run;
using NightPlanner.Api.Features.ScheduleImports.Submit;
using NightPlanner.Api.Features.ScheduleImports.Validate;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Registration of the schedule import feature.</summary>
internal static class ScheduleImportsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddScheduleImports(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ImportOptions>(configuration.GetSection(ImportOptions.SectionName));
        services.AddScoped<ValidateScheduleImportHandler>();
        services.AddScoped<ImportFileStore>();
        services.AddScoped<ArchiveStore>();
        services.AddKeyedScoped<IJobHandler, ScheduleImportHandler>(JobTypes.ScheduleImport);
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapScheduleImportsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapValidateScheduleImport();
        app.MapSubmitScheduleImport();
        return app;
    }
}