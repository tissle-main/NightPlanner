namespace NightPlanner.Domain.Targets;

public sealed record SkyDirection
{
    private readonly double x;
    private readonly double y;
    private readonly double z;

    public SkyDirection(double rightAscensionDeg, double declinationDeg)
    {
        double rightAscension = double.DegreesToRadians(rightAscensionDeg);
        double declination = double.DegreesToRadians(declinationDeg);
        this.x = Math.Cos(declination) * Math.Cos(rightAscension);
        this.y = Math.Cos(declination) * Math.Sin(rightAscension);
        this.z = Math.Sin(declination);
    }

    public double DegreesTo(SkyDirection other)
    {
        //The same angle as arccos in the specification, but found from the chord between the unit vectors. Arccos loses precision
        //near zero: identical targets give ~1e-6 degrees, which a ceiling turns into a whole slew minute.
        double dx = this.x - other.x;
        double dy = this.y - other.y;
        double dz = this.z - other.z;
        double halfChord = Math.Sqrt(dx * dx + dy * dy + dz * dz) / 2;

        //Rounding can push the value slightly above 1 for opposite points, where Math.Asin returns NaN.
        return double.RadiansToDegrees(2 * Math.Asin(Math.Min(halfChord, 1d)));
    }
}