using FluentValidation;
using NightPlanner.Api.Features.Series.Expire;
using NightPlanner.Api.Features.Series.Submit;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Series;

internal static class SeriesFeature
{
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
    public static IEndpointRouteBuilder MapSeriesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitSeries();
        app.MapSeries();
        return app;
    }
}