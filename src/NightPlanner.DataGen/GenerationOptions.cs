namespace NightPlanner.DataGen;

public sealed record GenerationOptions(DataScale Scale, ulong Seed, DateOnly Date)
{
    #region Static
    public const ulong DefaultSeed = 42;

    public static readonly DateOnly DefaultDate = new(2027, 1, 11);
    #endregion

    #region Instance
    public DateTimeOffset Now
    {
        get => new(Date, TimeOnly.MinValue, TimeSpan.Zero);
    }
    #endregion
}