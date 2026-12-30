using NightPlanner.Domain.Common;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Domain.Moon;

/// <summary>Position and illumination of the Moon at a site during one hour.</summary>
/// <param name="siteId">Site of the data.</param>
/// <param name="start">Start of the hour, UTC.</param>
/// <param name="isUp">Whether the Moon is above the horizon.</param>
/// <param name="illumination">Illuminated part of the lunar disk, in percent.</param>
/// <param name="rightAscensionDeg">Right ascension of the Moon, in degrees.</param>
/// <param name="declinationDeg">Declination of the Moon, in degrees.</param>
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
    /// <summary>Requires the start of a UTC hour.</summary>
    /// <param name="start">Start of the hour to check, UTC.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The time is not the start of a UTC hour.</exception>
    private static DateTimeOffset RequireWholeHour(DateTimeOffset start)
    {
        Guard.UtcMinute(start, nameof(start));
        if(start.Minute != 0)
        {
            throw new DomainException(ErrorCodes.MoonHourNotAligned, "Data about the Moon must start at a whole UTC hour.");
        }
        return start;
    }

    /// <summary>Requires an angle from 0 inclusive to 360 degrees exclusive.</summary>
    /// <param name="value">Value to check.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The angle is out of range.</exception>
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
    /// <summary>Identifier assigned by the database.</summary>
    public long Id { get; private set; }

    /// <summary>Site the data is for.</summary>
    public int SiteId { get; private set; } = siteId;

    /// <summary>Start of the hour, UTC.</summary>
    public DateTimeOffset Start { get; private set; } = RequireWholeHour(start);

    /// <summary>Whether the Moon is above the horizon.</summary>
    public bool IsUp { get; private set; } = isUp;

    /// <summary>Illuminated part of the lunar disk, in percent.</summary>
    public decimal Illumination { get; private set; } = Guard.InRange(
        value: illumination,
        min: Limits.PercentMin,
        max: Limits.PercentMax,
        code: ErrorCodes.MoonIlluminationInvalid,
        name: "Illumination"
    );

    /// <summary>Right ascension of the Moon, in degrees.</summary>
    public double RightAscensionDeg { get; private set; } = RequireRightAscension(rightAscensionDeg);

    /// <summary>Declination of the Moon, in degrees.</summary>
    public double DeclinationDeg { get; private set; } = Guard.InRange(
        value: declinationDeg,
        min: Target.MinDeclinationDeg,
        max: Target.MaxDeclinationDeg,
        code: ErrorCodes.MoonDeclinationInvalid,
        name: "Declination"
    );

    /// <summary>Takes the values of newer data for the same site and hour.</summary>
    /// <param name="newer">Newer data for the same site and hour.</param>
    /// <exception cref="DomainException">The data is for another site or hour.</exception>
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