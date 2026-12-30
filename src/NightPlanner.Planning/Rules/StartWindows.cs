namespace NightPlanner.Planning.Rules;

/// <summary>Immutable set of possible start minutes, stored as ordered ranges that do not overlap.</summary>
internal sealed class StartWindows
{
    #region Static
    /// <summary>Empty set.</summary>
    public static StartWindows None { get; } = new([]);

    /// <summary>Set of all minutes.</summary>
    public static StartWindows Any { get; } = new([new StartRange(int.MinValue, int.MaxValue)]);

    /// <summary>Creates a set from ranges in any order and merges the overlapping ones.</summary>
    /// <param name="ranges">Ranges in any order.</param>
    /// <returns>The new set.</returns>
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
    /// <summary>Ranges of the set in increasing order.</summary>
    private readonly List<StartRange> ranges;

    /// <summary>Whether no start is possible.</summary>
    public bool IsEmpty
    {
        get => this.ranges.Count == 0;
    }

    /// <summary>First possible start; the set must not be empty.</summary>
    public int Earliest
    {
        get => this.ranges[0].First;
    }

    /// <summary>Ranges of the set in increasing order.</summary>
    public IReadOnlyList<StartRange> Ranges
    {
        get => this.ranges;
    }

    private StartWindows(List<StartRange> ranges)
    {
        //Private: the ranges have to be sorted, disjoint and not empty.
        this.ranges = ranges;
    }

    /// <summary>Tells whether the range has common minutes with the set.</summary>
    /// <param name="excluded">Minutes to remove.</param>
    /// <returns><c>true</c> if the range has common minutes with the set; otherwise, <c>false</c>.</returns>
    private bool IsAffectedBy(StartRange excluded)
    {
        return this.ranges.Exists(r => r.First <= excluded.Last && excluded.First <= r.Last);
    }

    /// <summary>Returns all the minutes that are not in the set.</summary>
    /// <returns>All the minutes that are not in the set.</returns>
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

    /// <summary>Tells whether the minute is in the set.</summary>
    /// <param name="start">Start to check, in minutes from the start of the night.</param>
    /// <returns><c>true</c> if the minute is in the set; otherwise, <c>false</c>.</returns>
    public bool Contains(int start)
    {
        return this.ranges.Exists(r => r.Contains(start));
    }

    /// <summary>Returns the part of the set between two minutes, both inclusive.</summary>
    /// <param name="first">First minute of the part.</param>
    /// <param name="last">Last minute of the part, inclusive.</param>
    /// <returns>The part of the set between two minutes, both inclusive.</returns>
    public StartWindows Within(int first, int last)
    {
        return Of(this.ranges.Select(r => new StartRange(Math.Max(r.First, first), Math.Min(r.Last, last))));
    }

    /// <summary>Returns the minutes that are in both sets.</summary>
    /// <param name="other">Set to combine with.</param>
    /// <returns>The minutes that are in both sets.</returns>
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

    /// <summary>Returns the set without the minutes of the other one.</summary>
    /// <param name="excluded">Minutes to remove.</param>
    /// <returns>The set without the minutes of the other one.</returns>
    public StartWindows Except(StartWindows excluded)
    {
        //One pass over both sets, unlike excluding the ranges one by one.
        return Intersect(excluded.Invert());
    }

    /// <summary>Returns the set without the minutes of the range.</summary>
    /// <param name="excluded">Minutes to remove.</param>
    /// <returns>The set without the minutes of the range.</returns>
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