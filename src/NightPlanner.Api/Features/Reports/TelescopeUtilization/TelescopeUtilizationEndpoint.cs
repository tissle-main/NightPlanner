using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

internal static class TelescopeUtilizationEndpoint
{
    private const int UtilizationDecimals = 4;

    private static TelescopeUtilizationRowResponse ToResponse(UtilizationRow row)
    {
        return new TelescopeUtilizationRowResponse(
            SiteId: row.SiteId,
            TelescopeId: row.TelescopeId,
            WeekStart: row.WeekStart,
            NightMinutes: row.NightMinutes,
            ClosedMinutes: row.ClosedMinutes,
            CompletedMinutes: row.CompletedMinutes,
            ScheduledMinutes: row.ScheduledMinutes,
            ArchivedMinutes: row.ArchivedMinutes,
            Utilization: row.Utilization is decimal utilization ? Math.Round(utilization, UtilizationDecimals) : null
        );
    }
    private static async Task<Results<Ok<TelescopeUtilizationResponse>, ProblemHttpResult>> GetAsync(
        [AsParameters] TelescopeUtilizationQuery query,
        IValidator<TelescopeUtilizationQuery> validator,
        TelescopeUtilizationReader reader,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(query);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        UtilizationGrouping grouping = EnumNames.Parse<UtilizationGrouping>(query.GroupBy)!.Value;
        List<TelescopeNight> nights = await reader.ReadAsync(query.From!.Value, query.To!.Value, cancellationToken);
        IReadOnlyList<UtilizationRow> rows = UtilizationReport.Build(nights, grouping);
        return TypedResults.Ok(new TelescopeUtilizationResponse(rows.Select(ToResponse).ToList()));
    }

    public static IEndpointRouteBuilder MapTelescopeUtilization(this IEndpointRouteBuilder app)
    {
        app.MapGet("/telescope-utilization", GetAsync);
        return app;
    }
}