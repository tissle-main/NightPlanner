using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Features.Series;

/// <summary>Series in a response.</summary>
/// <param name="Id">Identifier of the series.</param>
/// <param name="ProgramId">Program of the series.</param>
/// <param name="Status">Current state.</param>
/// <param name="Instances">Number of instances.</param>
/// <param name="PeriodNights">Nights between neighbouring instances.</param>
/// <param name="ToleranceNights">How many nights earlier or later than its middle night an instance can be observed.</param>
/// <param name="AnchorNight">Middle night of the first instance.</param>
/// <param name="Items">Instances in their order.</param>
internal sealed record SeriesResponse(
    int Id,
    int ProgramId,
    string Status,
    int Instances,
    int PeriodNights,
    int ToleranceNights,
    DateOnly AnchorNight,
    IReadOnlyList<SeriesInstanceResponse> Items
)
{
    /// <summary>Converts a series to a response.</summary>
    /// <param name="series">Series to convert.</param>
    /// <param name="instances">Observation blocks of the series.</param>
    /// <returns>The converted response.</returns>
    public static SeriesResponse From(CadenceSeries series, IEnumerable<ObservationBlock> instances)
    {
        return new SeriesResponse(
            Id: series.Id,
            ProgramId: series.ProgramId,
            Status: series.Status.ToString(),
            Instances: series.InstanceCount,
            PeriodNights: series.PeriodNights,
            ToleranceNights: series.ToleranceNights,
            AnchorNight: series.AnchorNight,
            Items: instances.OrderBy(i => i.SeriesIndex).Select(
                i => new SeriesInstanceResponse(i.Id, i.SeriesIndex!.Value, i.FirstNight!.Value, i.LastNight!.Value, i.Status.ToString())
            ).ToList()
        );
    }
}