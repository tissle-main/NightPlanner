namespace NightPlanner.Planning.Rules;

/// <summary>Converts occupied time into the starts it makes impossible.</summary>
internal static class BlockedStarts
{
    /// <summary>Returns the starts at which an observation of this duration would overlap the occupied minutes.</summary>
    /// <param name="first">First occupied minute of the night.</param>
    /// <param name="end">End of the occupied time, in minutes from the start of the night, exclusive.</param>
    /// <param name="durationMinutes">Duration of the observation, in minutes.</param>
    /// <returns>The starts at which an observation of this duration would overlap the occupied minutes.</returns>
    public static StartRange Of(int first, int end, int durationMinutes)
    {
        //Every start at which a block of this duration overlaps the half-open interval [first, end).
        return new StartRange(first - durationMinutes + 1, end - 1);
    }
}