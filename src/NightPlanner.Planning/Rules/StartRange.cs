namespace NightPlanner.Planning.Rules;

/// <summary>Range of start minutes, both ends inclusive.</summary>
/// <param name="First">First minute of the range.</param>
/// <param name="Last">Last minute of the range.</param>
internal readonly record struct StartRange(int First, int Last)
{
    /// <summary>Tells whether the minute is within the range.</summary>
    /// <param name="start">Start to check, in minutes from the start of the night.</param>
    /// <returns><c>true</c> if the minute is within the range; otherwise, <c>false</c>.</returns>
    public bool Contains(int start)
    {
        return First <= start && start <= Last;
    }
}