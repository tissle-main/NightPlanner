using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Features.Series;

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