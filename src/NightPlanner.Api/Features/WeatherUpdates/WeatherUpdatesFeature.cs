using FluentValidation;
using NightPlanner.Api.Features.WeatherUpdates.Process;
using NightPlanner.Api.Features.WeatherUpdates.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.WeatherUpdates;

internal static class WeatherUpdatesFeature
{
    public static IServiceCollection AddWeatherUpdates(this IServiceCollection services)
    {
        services.AddKeyedScoped<IJobHandler, WeatherUpdateHandler>(JobTypes.WeatherUpdate);
        services.AddSingleton<IValidator<SubmitWeatherUpdateRequest>, SubmitWeatherUpdateValidator>();
        return services;
    }
    public static IEndpointRouteBuilder MapWeatherUpdatesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitWeatherUpdate();
        app.MapWeatherUpdate();
        return app;
    }
}