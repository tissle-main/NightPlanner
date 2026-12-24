namespace NightPlanner.Api.Features.Assignments;

internal static class AssignmentsFeature
{
    public static IServiceCollection AddAssignments(this IServiceCollection services)
    {
        services.AddScoped<AssignmentLifecycleHandler>();
        return services;
    }
    public static IEndpointRouteBuilder MapAssignmentsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapAssignmentLifecycle();
        return app;
    }
}