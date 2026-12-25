using FluentValidation;
using NightPlanner.Api.Features.MaintenanceWindows.Create;

namespace NightPlanner.Api.Features.MaintenanceWindows;

internal static class MaintenanceWindowsFeature
{
    public static IServiceCollection AddMaintenanceWindows(this IServiceCollection services)
    {
        services.AddScoped<CreateMaintenanceWindowHandler>();
        services.AddSingleton<IValidator<CreateMaintenanceWindowRequest>, CreateMaintenanceWindowValidator>();
        return services;
    }
    public static IEndpointRouteBuilder MapMaintenanceWindowsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapCreateMaintenanceWindow();
        app.MapBrowseMaintenanceWindows();
        return app;
    }
}