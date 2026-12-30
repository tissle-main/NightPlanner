namespace NightPlanner.Api.Features.Assignments;

/// <summary>Registration of the assignment feature.</summary>
internal static class AssignmentsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddAssignments(this IServiceCollection services)
    {
        services.AddScoped<AssignmentLifecycleHandler>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapAssignmentsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapAssignmentLifecycle();
        return app;
    }
}