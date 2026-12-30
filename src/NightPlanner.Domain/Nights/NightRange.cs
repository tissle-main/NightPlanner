namespace NightPlanner.Domain.Nights;

/// <summary>Range of night dates, both ends inclusive.</summary>
/// <param name="First">First night of the range.</param>
/// <param name="Last">Last night of the range.</param>
public sealed record NightRange(DateOnly First, DateOnly Last)
{
    /// <summary>Tells whether the night is within the range.</summary>
    /// <param name="night">Date of the night to check.</param>
    /// <returns><c>true</c> if the night is within the range; otherwise, <c>false</c>.</returns>
    public bool Contains(DateOnly night)
    {
        return First <= night && night <= Last;
    }
}