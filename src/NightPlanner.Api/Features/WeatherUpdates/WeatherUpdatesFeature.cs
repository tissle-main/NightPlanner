using FluentValidation;
using NightPlanner.Api.Features.WeatherUpdates.Process;
using NightPlanner.Api.Features.WeatherUpdates.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Registration of the weather update feature.</summary>
internal static class WeatherUpdatesFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddWeatherUpdates(this IServiceCollection services)
    {
        services.AddKeyedScoped<IJobHandler, WeatherUpdateHandler>(JobTypes.WeatherUpdate);
        services.AddSingleton<IValidator<SubmitWeatherUpdateRequest>, SubmitWeatherUpdateValidator>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapWeatherUpdatesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitWeatherUpdate();
        app.MapWeatherUpdate();
        return app;
    }
}