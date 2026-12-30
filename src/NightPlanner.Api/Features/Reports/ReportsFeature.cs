using FluentValidation;
using NightPlanner.Api.Features.Reports.ProgramQuotas;
using NightPlanner.Api.Features.Reports.TelescopeUtilization;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Reports;

/// <summary>Registration of the reports.</summary>
internal static class ReportsFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddReports(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<TelescopeUtilizationQuery>, TelescopeUtilizationQueryValidator>();
        services.AddScoped<TelescopeUtilizationReader>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/reports").WithTags("Reports");
        group.ProducesProblem(StatusCodes.Status403Forbidden);
        group.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        group.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner, Roles.Analyst);
        });
        group.MapTelescopeUtilization();
        group.MapProgramQuotas();
        return app;
    }
}