namespace NightPlanner.Domain.Targets;

/// <summary>Direction on the celestial sphere, stored as a unit vector.</summary>
public sealed record SkyDirection
{
    /// <summary>Component towards right ascension 0 on the celestial equator.</summary>
    private readonly double x;

    /// <summary>Component towards right ascension 90 degrees on the celestial equator.</summary>
    private readonly double y;

    /// <summary>Component towards the north celestial pole.</summary>
    private readonly double z;

    /// <summary>Creates a direction from equatorial coordinates in degrees.</summary>
    /// <param name="rightAscensionDeg">Right ascension, in degrees.</param>
    /// <param name="declinationDeg">Declination, in degrees.</param>
    public SkyDirection(double rightAscensionDeg, double declinationDeg)
    {
        double rightAscension = double.DegreesToRadians(rightAscensionDeg);
        double declination = double.DegreesToRadians(declinationDeg);
        this.x = Math.Cos(declination) * Math.Cos(rightAscension);
        this.y = Math.Cos(declination) * Math.Sin(rightAscension);
        this.z = Math.Sin(declination);
    }

    /// <summary>Returns the angle between the directions, in degrees.</summary>
    /// <param name="other">Direction to measure the angle to.</param>
    /// <returns>The angle between the directions, in degrees.</returns>
    public double DegreesTo(SkyDirection other)
    {
        //The angle is found from the chord between the unit vectors and not as arccos of their dot product. Arccos loses precision
        //near zero: identical targets give ~1e-6 degrees, which a ceiling turns into a whole slew minute.
        double dx = this.x - other.x;
        double dy = this.y - other.y;
        double dz = this.z - other.z;
        double halfChord = Math.Sqrt(dx * dx + dy * dy + dz * dz) / 2;

        //Rounding can push the value slightly above 1 for opposite points, where Math.Asin returns NaN.
        return double.RadiansToDegrees(2 * Math.Asin(Math.Min(halfChord, 1d)));
    }
}