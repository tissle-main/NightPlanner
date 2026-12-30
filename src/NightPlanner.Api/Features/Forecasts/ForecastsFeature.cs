using NightPlanner.Api.Features.Forecasts.Run;
using NightPlanner.Api.Features.Forecasts.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Registration of the forecast feature.</summary>
internal static class ForecastsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddForecasts(this IServiceCollection services)
    {
        services.AddScoped<ForecastLoader>();
        services.AddKeyedScoped<IJobHandler, ForecastHandler>(JobTypes.Forecast);
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapForecastsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitForecast();
        return app;
    }
}