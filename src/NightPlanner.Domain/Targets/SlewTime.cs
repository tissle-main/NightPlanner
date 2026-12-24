namespace NightPlanner.Domain.Targets;

public static class SlewTime
{
    private const double RoundingTolerance = 1e-9;

    public static int Minutes(SkyDirection from, SkyDirection to, double slewRateDegPerMin, int settleMinutes)
    {
        //Without the tolerance 30 degrees at 10 degrees per minute could take 4 minutes: the angle is computed as 30.000000000000004.
        double slewing = from.DegreesTo(to) / slewRateDegPerMin;
        return (int)Math.Ceiling(slewing - RoundingTolerance) + settleMinutes;
    }
}