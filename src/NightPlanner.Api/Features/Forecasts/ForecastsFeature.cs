using NightPlanner.Api.Features.Forecasts.Run;
using NightPlanner.Api.Features.Forecasts.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Forecasts;

internal static class ForecastsFeature
{
    public static IServiceCollection AddForecasts(this IServiceCollection services)
    {
        services.AddScoped<ForecastLoader>();
        services.AddKeyedScoped<IJobHandler, ForecastHandler>(JobTypes.Forecast);
        return services;
    }
    public static IEndpointRouteBuilder MapForecastsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitForecast();
        return app;
    }
}