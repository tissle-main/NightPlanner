namespace NightPlanner.Planning.Rules;

internal sealed class StartWindows
{
    #region Static
    public static StartWindows None { get; } = new([]);
    public static StartWindows Any { get; } = new([new StartRange(int.MinValue, int.MaxValue)]);

    public static StartWindows Of(IEnumerable<StartRange> ranges)
    {
        List<StartRange> merged = [];
        foreach(StartRange range in Ordered())
        {
            if(Joins(range))
            {
                merged[^1] = merged[^1] with
                {
                    Last = Math.Max(merged[^1].Last, range.Last),
                };
                continue;
            }
            merged.Add(range);
        }
        return merged.Count == 0 ? None : new StartWindows(merged);

        IEnumerable<StartRange> Ordered()
        {
            return ranges.Where(r => r.First <= r.Last).OrderBy(r => r.First);
        }

        bool Joins(StartRange range)
        {
            return merged.Count > 0 && range.First <= merged[^1].Last;
        }
    }
    #endregion

    #region Instance
    private readonly List<StartRange> ranges;

    public bool IsEmpty
    {
        get => this.ranges.Count == 0;
    }
    public int Earliest
    {
        get => this.ranges[0].First;
    }
    public IReadOnlyList<StartRange> Ranges
    {
        get => this.ranges;
    }

    private StartWindows(List<StartRange> ranges)
    {
        //Private: the ranges have to be sorted, disjoint and not empty.
        this.ranges = ranges;
    }

    private bool IsAffectedBy(StartRange excluded)
    {
        return this.ranges.Exists(r => r.First <= excluded.Last && excluded.First <= r.Last);
    }
    private StartWindows Invert()
    {
        List<StartRange> gaps = [];
        long next = int.MinValue;
        foreach(StartRange range in this.ranges)
        {
            if(next < range.First)
            {
                gaps.Add(new StartRange((int)next, range.First - 1));
            }
            next = (long)range.Last + 1;
        }
        if(next <= int.MaxValue)
        {
            gaps.Add(new StartRange((int)next, int.MaxValue));
        }
        return gaps.Count == 0 ? None : new StartWindows(gaps);
    }
    public bool Contains(int start)
    {
        return this.ranges.Exists(r => r.Contains(start));
    }
    public StartWindows Within(int first, int last)
    {
        return Of(this.ranges.Select(r => new StartRange(Math.Max(r.First, first), Math.Min(r.Last, last))));
    }
    public StartWindows Intersect(StartWindows other)
    {
        List<StartRange> common = [];
        int left = 0;
        int right = 0;
        while(HasBoth())
        {
            StartRange a = this.ranges[left];
            StartRange b = other.ranges[right];
            int first = Math.Max(a.First, b.First);
            int last = Math.Min(a.Last, b.Last);
            if(first <= last)
            {
                common.Add(new StartRange(first, last));
            }
            if(a.Last < b.Last)
            {
                left++;
            }
            else
            {
                right++;
            }
        }
        return common.Count == 0 ? None : new StartWindows(common);

        bool HasBoth()
        {
            return left < this.ranges.Count && right < other.ranges.Count;
        }
    }
    public StartWindows Except(StartWindows excluded)
    {
        //One pass over both sets, unlike excluding the ranges one by one.
        return Intersect(excluded.Invert());
    }
    public StartWindows Except(StartRange excluded)
    {
        if(!IsAffectedBy(excluded))
        {
            return this;
        }
        List<StartRange> rest = [];
        foreach(StartRange range in this.ranges)
        {
            if(IsApart(range, excluded))
            {
                rest.Add(range);
                continue;
            }
            if(range.First < excluded.First)
            {
                rest.Add(range with
                {
                    Last = excluded.First - 1,
                });
            }
            if(excluded.Last < range.Last)
            {
                rest.Add(range with
                {
                    First = excluded.Last + 1,
                });
            }
        }
        return rest.Count == 0 ? None : new StartWindows(rest);

        static bool IsApart(StartRange range, StartRange excluded)
        {
            return range.Last < excluded.First || excluded.Last < range.First;
        }
    }
    #endregion
}