using FluentValidation;
using NightPlanner.Api.Features.Reports.ProgramQuotas;
using NightPlanner.Api.Features.Reports.TelescopeUtilization;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Reports;

internal static class ReportsFeature
{
    public static IServiceCollection AddReports(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<TelescopeUtilizationQuery>, TelescopeUtilizationQueryValidator>();
        services.AddScoped<TelescopeUtilizationReader>();
        return services;
    }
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