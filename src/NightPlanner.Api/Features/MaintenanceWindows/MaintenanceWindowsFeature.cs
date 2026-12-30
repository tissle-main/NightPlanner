using FluentValidation;
using NightPlanner.Api.Features.MaintenanceWindows.Create;

namespace NightPlanner.Api.Features.MaintenanceWindows;

/// <summary>Registration of the maintenance window feature.</summary>
internal static class MaintenanceWindowsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddMaintenanceWindows(this IServiceCollection services)
    {
        services.AddScoped<CreateMaintenanceWindowHandler>();
        services.AddSingleton<IValidator<CreateMaintenanceWindowRequest>, CreateMaintenanceWindowValidator>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapMaintenanceWindowsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapCreateMaintenanceWindow();
        app.MapBrowseMaintenanceWindows();
        return app;
    }
}