using FluentValidation;
using NightPlanner.Api.Features.Series.Expire;
using NightPlanner.Api.Features.Series.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Series;

/// <summary>Registration of the series feature.</summary>
internal static class SeriesFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddSeries(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidator<SubmitSeriesRequest>, SubmitSeriesValidator>();
        services.AddScoped<SubmitSeriesHandler>();
        services.AddScoped<SeriesExpiryHandler>();
        services.Configure<SeriesOptions>(configuration.GetSection(SeriesOptions.SectionName));
        if(JobOptions.AreEnabled(configuration))
        {
            services.AddHostedService<SeriesExpiryWorker>();
        }
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSeriesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitSeries();
        app.MapSeries();
        return app;
    }
}