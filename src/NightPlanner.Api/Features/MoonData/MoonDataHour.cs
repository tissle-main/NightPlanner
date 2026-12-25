using NightPlanner.Domain.Moon;

namespace NightPlanner.Api.Features.MoonData;

internal sealed record MoonDataHour(
    DateTimeOffset? Start,
    bool? MoonUp,
    decimal? Illumination,
    double? RightAscensionDeg,
    double? DeclinationDeg
)
{
    public MoonHour ToDomain(int siteId)
    {
        return new MoonHour(
            siteId: siteId,
            start: Start!.Value,
            isUp: MoonUp!.Value,
            illumination: Illumination!.Value,
            rightAscensionDeg: RightAscensionDeg!.Value,
            declinationDeg: DeclinationDeg!.Value
        );
    }
}