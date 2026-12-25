using NightPlanner.Api.Features.NightConfigurations.Propose;

namespace NightPlanner.Api.Features.NightConfigurations;

internal static class NightConfigurationsFeature
{
    public static IServiceCollection AddNightConfigurations(this IServiceCollection services)
    {
        services.AddScoped<ProposeConfigurationHandler>();
        return services;
    }
    public static IEndpointRouteBuilder MapNightConfigurationsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapNightConfiguration();
        app.MapProposeConfiguration();
        return app;
    }
}