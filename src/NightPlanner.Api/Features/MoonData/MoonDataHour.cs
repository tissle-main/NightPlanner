using NightPlanner.Domain.Moon;

namespace NightPlanner.Api.Features.MoonData;

/// <summary>Data about the Moon for one hour.</summary>
/// <param name="Start">Start of the hour, UTC.</param>
/// <param name="MoonUp">Whether the Moon is above the horizon.</param>
/// <param name="Illumination">Illuminated part of the lunar disk, in percent.</param>
/// <param name="RightAscensionDeg">Right ascension, in degrees.</param>
/// <param name="DeclinationDeg">Declination, in degrees.</param>
internal sealed record MoonDataHour(
    DateTimeOffset? Start,
    bool? MoonUp,
    decimal? Illumination,
    double? RightAscensionDeg,
    double? DeclinationDeg
)
{
    /// <summary>Converts complete data to a domain object, which checks the values.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <returns>The checked data.</returns>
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