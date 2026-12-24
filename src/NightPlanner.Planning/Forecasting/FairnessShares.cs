namespace NightPlanner.Planning.Forecasting;

internal sealed class FairnessShares(IReadOnlyDictionary<int, int> thisAllocatedMinutes)
{
    #region Static
    public const int MaxBonus = 30;
    private const int BonusPerShare = 100;

    public static int BonusOf(decimal targetShare, decimal actualShare)
    {
        decimal lag = Math.Max(0m, targetShare - actualShare);
        return (int)Math.Min(MaxBonus, Math.Round(BonusPerShare * lag, MidpointRounding.AwayFromZero));
    }
    #endregion

    #region Instance
    private readonly long totalAllocated = thisAllocatedMinutes.Values.Sum(m => (long)m);
    private readonly Dictionary<int, long> planned = thisAllocatedMinutes.Keys.ToDictionary(id => id, _ => 0L);
    private long totalPlanned;

    public decimal MaxDeviation
    {
        get
        {
            IEnumerable<decimal> deviations = thisAllocatedMinutes.Keys.Select(id => Math.Abs(TargetOf(id)!.Value - ActualOf(id)!.Value));
            return deviations.DefaultIfEmpty().Max();
        }
    }

    public void Add(int programId, int minutes)
    {
        //A program without pending blocks at the start of the horizon takes no part in the shares.
        if(this.planned.TryGetValue(programId, out long before))
        {
            this.planned[programId] = before + minutes;
            this.totalPlanned += minutes;
        }
    }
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