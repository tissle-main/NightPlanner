using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Targets;

/// <summary>Celestial object with fixed equatorial coordinates.</summary>
/// <param name="name">Name of the target.</param>
/// <param name="rightAscensionDeg">Right ascension, in degrees.</param>
/// <param name="declinationDeg">Declination, in degrees.</param>
public sealed class Target(string name, double rightAscensionDeg, double declinationDeg)
{
    #region Static
    /// <summary>Upper bound of the right ascension, exclusive, in degrees.</summary>
    public const double FullCircleDeg = 360d;

    /// <summary>Declination of the south celestial pole, in degrees.</summary>
    public const double MinDeclinationDeg = -90d;

    /// <summary>Declination of the north celestial pole, in degrees.</summary>
    public const double MaxDeclinationDeg = 90d;

    /// <summary>Requires an angle from 0 inclusive to 360 degrees exclusive.</summary>
    /// <param name="value">Value to check.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The angle is out of range.</exception>
    private static double RequireRightAscension(double value)
    {
        if(!IsFullCircleAngle(value))
        {
            throw new DomainException(ErrorCodes.TargetRightAscensionInvalid, "Right ascension must be in [0, 360) degrees.");
        }
        return value;

        static bool IsFullCircleAngle(double value)
        {
            return value >= 0d && value < FullCircleDeg;
        }
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Name of the target.</summary>
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.TargetNameInvalid, "Target name");

    /// <summary>Right ascension, in degrees.</summary>
    public double RightAscensionDeg { get; private set; } = RequireRightAscension(rightAscensionDeg);

    /// <summary>Declination, in degrees.</summary>
    public double DeclinationDeg { get; private set; } = Guard.InRange(
        value: declinationDeg,
        min: MinDeclinationDeg,
        max: MaxDeclinationDeg,
        code: ErrorCodes.TargetDeclinationInvalid,
        name: "Declination"
    );
    #endregion
}