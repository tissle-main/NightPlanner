using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Planning.Reports;

namespace NightPlanner.Api.Features.Reports.TelescopeUtilization;

/// <summary>Endpoint of the report on telescope utilization.</summary>
internal static class TelescopeUtilizationEndpoint
{
    /// <summary>Decimal places of the utilization.</summary>
    private const int UtilizationDecimals = 4;

    /// <summary>Converts a row of the report to a response.</summary>
    /// <param name="row">Row to convert.</param>
    /// <returns>The converted response.</returns>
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

    /// <summary>Returns the report for the period.</summary>
    /// <param name="query">Parameters of the request.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the report, or an error response.</returns>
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

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapTelescopeUtilization(this IEndpointRouteBuilder app)
    {
        app.MapGet("/telescope-utilization", GetAsync);
        return app;
    }
}