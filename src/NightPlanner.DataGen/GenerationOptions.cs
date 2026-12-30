namespace NightPlanner.DataGen;

/// <summary>Options that fully determine the generated data.</summary>
/// <param name="Scale">Size of the data.</param>
/// <param name="Seed">Seed of the random numbers.</param>
/// <param name="Date">Date that the data treats as today.</param>
public sealed record GenerationOptions(DataScale Scale, ulong Seed, DateOnly Date)
{
    #region Static
    /// <summary>Seed used when none is given.</summary>
    public const ulong DefaultSeed = 42;

    /// <summary>Date used when none is given.</summary>
    public static readonly DateOnly DefaultDate = new(2027, 1, 11);
    #endregion

    #region Instance
    /// <summary>Moment that the data treats as the current one.</summary>
    public DateTimeOffset Now
    {
        get => new(Date, TimeOnly.MinValue, TimeSpan.Zero);
    }
    #endregion
}