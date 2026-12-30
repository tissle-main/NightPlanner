namespace NightPlanner.Domain.Targets;

/// <summary>Time a telescope needs to turn from one target to another.</summary>
public static class SlewTime
{
    /// <summary>Excess over a whole minute that counts as a rounding error.</summary>
    private const double RoundingTolerance = 1e-9;

    /// <summary>Returns the slewing time rounded up to a whole minute plus the settle time.</summary>
    /// <param name="from">Direction to turn from.</param>
    /// <param name="to">Direction to turn to.</param>
    /// <param name="slewRateDegPerMin">Speed of turning, in degrees per minute.</param>
    /// <param name="settleMinutes">Time to settle after a slew, in minutes.</param>
    /// <returns>The slewing time rounded up to a whole minute plus the settle time.</returns>
    public static int Minutes(SkyDirection from, SkyDirection to, double slewRateDegPerMin, int settleMinutes)
    {
        //Without the tolerance 30 degrees at 10 degrees per minute could take 4 minutes: the angle is computed as 30.000000000000004.
        double slewing = from.DegreesTo(to) / slewRateDegPerMin;
        return (int)Math.Ceiling(slewing - RoundingTolerance) + settleMinutes;
    }
}