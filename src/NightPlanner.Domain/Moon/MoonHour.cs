using NightPlanner.Domain.Common;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Domain.Moon;

public sealed class MoonHour(
    int siteId,
    DateTimeOffset start,
    bool isUp,
    decimal illumination,
    double rightAscensionDeg,
    double declinationDeg
)
{
    #region Static
    private static DateTimeOffset RequireWholeHour(DateTimeOffset start)
    {
        Guard.UtcMinute(start, nameof(start));
        if(start.Minute != 0)
        {
            throw new DomainException(ErrorCodes.MoonHourNotAligned, "Data about the Moon must start at a whole UTC hour.");
        }
        return start;
    }
    private static double RequireRightAscension(double value)
    {
        if(value is not (>= 0d and < Target.FullCircleDeg))
        {
            throw new DomainException(ErrorCodes.MoonRightAscensionInvalid, "Right ascension must be in [0, 360) degrees.");
        }
        return value;
    }
    #endregion

    #region Instance
    public long Id { get; private set; }
    public int SiteId { get; private set; } = siteId;
    public DateTimeOffset Start { get; private set; } = RequireWholeHour(start);
    public bool IsUp { get; private set; } = isUp;
    public decimal Illumination { get; private set; } = Guard.InRange(
        value: illumination,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.MoonIlluminationInvalid,
        name: "Illumination"
    );
    public double RightAscensionDeg { get; private set; } = RequireRightAscension(rightAscensionDeg);
    public double DeclinationDeg { get; private set; } = Guard.InRange(
        value: declinationDeg,
        min: Target.MinDeclinationDeg,
        max: Target.MaxDeclinationDeg,
        code: ErrorCodes.MoonDeclinationInvalid,
        name: "Declination"
    );

    public void Replace(MoonHour newer)
    {
        if(!IsSameHour(newer))
        {
            throw new DomainException(ErrorCodes.MoonHourMismatch, "Only data for the same site and hour can replace this one.");
        }
        IsUp = newer.IsUp;
        Illumination = newer.Illumination;
        RightAscensionDeg = newer.RightAscensionDeg;
        DeclinationDeg = newer.DeclinationDeg;

        bool IsSameHour(MoonHour other)
        {
            return other.SiteId == SiteId && other.Start == Start;
        }
    }
    #endregion
}