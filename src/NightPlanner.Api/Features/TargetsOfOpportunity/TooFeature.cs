using FluentValidation;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal static class TooFeature
{
    public static IServiceCollection AddTargetsOfOpportunity(this IServiceCollection services)
    {
        services.AddScoped<CreateTooHandler>();
        services.AddSingleton<IValidator<CreateTooRequest>, CreateTooValidator>();
        return services;
    }
    public static IEndpointRouteBuilder MapTargetsOfOpportunityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapCreateToo();
        return app;
    }
}