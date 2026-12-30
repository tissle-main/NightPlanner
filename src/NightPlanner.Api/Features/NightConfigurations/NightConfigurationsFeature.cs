using FluentValidation;
using NightPlanner.Api.Features.NightConfigurations.Change;
using NightPlanner.Api.Features.NightConfigurations.Propose;

namespace NightPlanner.Api.Features.NightConfigurations;

/// <summary>Registration of the night configuration feature.</summary>
internal static class NightConfigurationsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddNightConfigurations(this IServiceCollection services)
    {
        services.AddScoped<ProposeConfigurationHandler>();
        services.AddScoped<ChangeConfigurationHandler>();
        services.AddSingleton<IValidator<ChangeConfigurationRequest>, ChangeConfigurationValidator>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapNightConfigurationsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapNightConfiguration();
        app.MapProposeConfiguration();
        app.MapChangeConfiguration();
        return app;
    }
}