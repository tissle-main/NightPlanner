using FluentValidation;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Registration of the target of opportunity feature.</summary>
internal static class TooFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddTargetsOfOpportunity(this IServiceCollection services)
    {
        services.AddScoped<CreateTooHandler>();
        services.AddSingleton<IValidator<CreateTooRequest>, CreateTooValidator>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapTargetsOfOpportunityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapCreateToo();
        return app;
    }
}