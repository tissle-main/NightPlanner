using NightPlanner.Api.Features.Plans.BuildDraft;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Plans;

internal static class PlansFeature
{
    public static IServiceCollection AddPlans(this IServiceCollection services)
    {
        services.AddSingleton<PlanningMetrics>();
        services.AddScoped<PlanningSnapshotLoader>();
        services.AddScoped<PlanReader>();
        services.AddScoped<BuildDraftHandler>();
        return services;
    }
    public static IEndpointRouteBuilder MapPlansEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapBuildDraft();
        app.MapBrowsePlans();
        return app;
    }
}