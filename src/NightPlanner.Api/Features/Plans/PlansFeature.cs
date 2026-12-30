using FluentValidation;
using NightPlanner.Api.Features.Plans.BuildDraft;
using NightPlanner.Api.Features.Plans.BuildNightDrafts;
using NightPlanner.Api.Features.Plans.ChangeAssignments;
using NightPlanner.Api.Features.Plans.Publish;
using NightPlanner.Api.Features.Plans.Replan;
using NightPlanner.Api.Features.Plans.Rollback;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Registration of the plan feature.</summary>
internal static class PlansFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddPlans(this IServiceCollection services)
    {
        services.AddScoped<PublishedBlocks>();
        services.AddScoped<NightCalendar>();
        services.AddSingleton<PlanningMetrics>();
        services.AddScoped<PlanningSnapshotLoader>();
        services.AddScoped<PlanReader>();
        services.AddScoped<PlanOpener>();
        services.AddScoped<PlanReplanner>();
        services.AddScoped<IdempotencyStore>();
        services.AddScoped<DraftWriter>();
        services.AddScoped<BuildDraftHandler>();
        services.AddScoped<BuildNightDraftsHandler>();
        services.AddScoped<PublishPlanHandler>();
        services.AddScoped<ChangeAssignmentsHandler>();
        services.AddScoped<RollbackHandler>();
        services.AddSingleton<IValidator<ChangeAssignmentsRequest>, ChangeAssignmentsValidator>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapPlansEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapBuildDraft();
        app.MapBuildNightDrafts();
        app.MapBrowsePlans();
        app.MapPublishedPlan();
        app.MapPublishPlan();
        app.MapChangeAssignments();
        app.MapPlanVersions();
        app.MapRollback();
        return app;
    }
}