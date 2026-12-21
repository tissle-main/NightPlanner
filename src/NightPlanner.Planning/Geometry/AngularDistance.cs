namespace NightPlanner.Planning.Geometry;

public static class AngularDistance
{
    public static double Degrees(double rightAscension1, double declination1, double rightAscension2, double declination2)
    {
        //Haversine form of the arccos formula from the specification: arccos loses precision near zero
        //(identical targets give ~1e-6 degrees, which a ceiling turns into a whole slew minute), haversine stays exact.
        double dec1 = double.DegreesToRadians(declination1);
        double dec2 = double.DegreesToRadians(declination2);
        double halfDeltaDec = double.DegreesToRadians(declination2 - declination1) / 2;
        double halfDeltaRa = double.DegreesToRadians(rightAscension2 - rightAscension1) / 2;
        double sinHalfDec = Math.Sin(halfDeltaDec);
        double sinHalfRa = Math.Sin(halfDeltaRa);
        double haversine = sinHalfDec * sinHalfDec + Math.Cos(dec1) * Math.Cos(dec2) * sinHalfRa * sinHalfRa;

        //Rounding can push the value slightly above 1 for opposite points, where Math.Asin returns NaN.
        double clamped = Math.Clamp(haversine, 0d, 1d);
        return double.RadiansToDegrees(2 * Math.Asin(Math.Sqrt(clamped)));
    }
}