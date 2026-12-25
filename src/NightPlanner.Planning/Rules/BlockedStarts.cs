namespace NightPlanner.Planning.Rules;

internal static class BlockedStarts
{
    public static StartRange Of(int first, int end, int durationMinutes)
    {
        //Every start at which a block of this duration overlaps the half-open interval [first, end).
        return new StartRange(first - durationMinutes + 1, end - 1);
    }
}