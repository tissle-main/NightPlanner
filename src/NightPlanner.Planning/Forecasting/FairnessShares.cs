namespace NightPlanner.Planning.Forecasting;

/// <summary>Compares the time programs get in a forecast with the shares that follow from their quotas.</summary>
/// <param name="thisAllocatedMinutes">Quota by program, in minutes.</param>
internal sealed class FairnessShares(IReadOnlyDictionary<int, int> thisAllocatedMinutes)
{
    #region Static
    /// <summary>Largest bonus to the score of a block.</summary>
    public const int MaxBonus = 30;

    /// <summary>Bonus for lagging behind by the whole time, before the upper limit is applied.</summary>
    private const int BonusPerShare = 100;

    /// <summary>Returns the bonus for a program that gets less than its target share, or zero.</summary>
    /// <param name="targetShare">Share of time that the program should get, from 0 to 1.</param>
    /// <param name="actualShare">Share of time that the program gets, from 0 to 1.</param>
    /// <returns>The bonus for a program that gets less than its target share, or zero.</returns>
    public static int BonusOf(decimal targetShare, decimal actualShare)
    {
        decimal lag = Math.Max(0m, targetShare - actualShare);
        return (int)Math.Min(MaxBonus, Math.Round(BonusPerShare * lag, MidpointRounding.AwayFromZero));
    }
    #endregion

    #region Instance
    /// <summary>Sum of the quotas of all the competing programs, in minutes.</summary>
    private readonly long totalAllocated = thisAllocatedMinutes.Values.Sum(m => (long)m);

    /// <summary>Minutes planned so far for each program.</summary>
    private readonly Dictionary<int, long> planned = thisAllocatedMinutes.Keys.ToDictionary(id => id, _ => 0L);

    /// <summary>Minutes planned so far for all the programs.</summary>
    private long totalPlanned;

    /// <summary>Largest difference between the target and actual shares of a program.</summary>
    public decimal MaxDeviation
    {
        get
        {
            IEnumerable<decimal> deviations = thisAllocatedMinutes.Keys.Select(id => Math.Abs(TargetOf(id)!.Value - ActualOf(id)!.Value));
            return deviations.DefaultIfEmpty().Max();
        }
    }

    /// <summary>Counts planned minutes of a program.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="minutes">Number of planned minutes.</param>
    public void Add(int programId, int minutes)
    {
        //A program without pending blocks at the start of the horizon takes no part in the shares.
        if(this.planned.TryGetValue(programId, out long before))
        {
            this.planned[programId] = before + minutes;
            this.totalPlanned += minutes;
        }
    }

    /// <summary>Returns the share of time a program should get, or null when it does not compete.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <returns>The share of time a program should get, or null when it does not compete.</returns>
    public decimal? TargetOf(int programId)
    {
        if(!thisAllocatedMinutes.TryGetValue(programId, out int minutes))
        {
            return null;
        }
        if(this.totalAllocated == 0)
        {
            return 0m;
        }
        return (decimal)minutes / this.totalAllocated;
    }

    /// <summary>Returns the share of time a program has got so far, or null when it does not compete.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <returns>The share of time a program has got so far, or null when it does not compete.</returns>
    public decimal? ActualOf(int programId)
    {
        if(!this.planned.TryGetValue(programId, out long minutes))
        {
            return null;
        }
        if(this.totalPlanned == 0)
        {
            return TargetOf(programId);
        }
        return (decimal)minutes / this.totalPlanned;
    }

    /// <summary>Returns the current bonus of a program.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <returns>The current bonus of a program.</returns>
    public int BonusOf(int programId)
    {
        if(TargetOf(programId) is not decimal target)
        {
            return 0;
        }
        if(ActualOf(programId) is not decimal actual)
        {
            return 0;
        }
        return BonusOf(target, actual);
    }
    #endregion
}