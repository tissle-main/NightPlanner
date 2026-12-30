using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Planning.Forecasting;

/// <summary>Simulates the planning of many nights in a row.</summary>
public sealed class HorizonForecaster
{
    /// <summary>Data of the forecast.</summary>
    private readonly ForecastInput input;

    /// <summary>Strategy that fills the nights without a published plan.</summary>
    private readonly IPlanningStrategy strategy;

    /// <summary>All the blocks by identifier.</summary>
    private readonly Dictionary<int, PlanningBlock> blocks;

    /// <summary>Blocks that wait to be planned at the start of the forecast.</summary>
    private readonly List<PlanningBlock> demand;

    /// <summary>Shares of time of the programs.</summary>
    private readonly FairnessShares shares;

    /// <summary>State of the series during the simulation.</summary>
    private readonly SimulatedSeries series;

    /// <summary>Moments when the planned blocks end.</summary>
    private readonly Dictionary<int, DateTimeOffset> finished = [];

    /// <summary>Blocks that already have a place.</summary>
    private readonly HashSet<int> taken = [];

    /// <summary>Minutes of each program in the published plans.</summary>
    private readonly Dictionary<int, int> publishedMinutes = [];

    /// <summary>Minutes of each program added by the simulation.</summary>
    private readonly Dictionary<int, int> plannedMinutes = [];

    /// <summary>Value of the nights simulated so far.</summary>
    private decimal planValue;

    /// <summary>Prepares a forecast from loaded data.</summary>
    /// <param name="input">Data of the horizon.</param>
    public HorizonForecaster(ForecastInput input)
    {
        this.input = input;
        this.strategy = PlanningStrategies.All.Single(s => s.Name == input.Strategy);
        this.blocks = input.Nights.SelectMany(n => n.Snapshot.Blocks).DistinctBy(b => b.Id).ToDictionary(b => b.Id);
        IEnumerable<PlanningBlock> pending = this.blocks.Values.Where(b => b.Status == ObservationBlockStatus.Pending && b.ProgramId is not null);
        this.demand = pending.OrderBy(b => b.Id).ToList();
        HashSet<int> competing = this.demand.Select(b => b.ProgramId!.Value).ToHashSet();
        this.shares = new(input.Programs.Where(p => competing.Contains(p.Id)).ToDictionary(p => p.Id, p => p.AllocatedMinutes));
        this.series = new(input.Series, input.From);
    }

    /// <summary>Tells whether the block still waits for a place.</summary>
    /// <param name="block">Block to check.</param>
    /// <returns><c>true</c> if the block still waits for a place; otherwise, <c>false</c>.</returns>
    private bool IsCandidate(PlanningBlock block)
    {
        if(!IsOpen())
        {
            return false;
        }
        return block.SeriesId is not int seriesId || !this.series.HasFailed(seriesId);

        bool IsOpen()
        {
            return block.Status == ObservationBlockStatus.Pending && block.ProgramId is not null && !this.taken.Contains(block.Id);
        }
    }

    /// <summary>Returns the block with the predecessors planned earlier in the horizon marked as completed.</summary>
    /// <param name="block">Observation block.</param>
    /// <returns>The block with the predecessors planned earlier in the horizon marked as completed.</returns>
    private PlanningBlock WithFinishedPredecessors(PlanningBlock block)
    {
        //What was planned for an earlier night of the horizon counts as completed at the end of its assignment.
        if(!block.Dependencies.Any(IsSimulated))
        {
            return block;
        }
        return block with
        {
            Dependencies = block.Dependencies.Select(Complete).ToList(),
        };

        bool IsSimulated(PlanningDependency dependency)
        {
            return dependency.PredecessorCompletedAt is null && this.finished.ContainsKey(dependency.PredecessorId);
        }

        PlanningDependency Complete(PlanningDependency dependency)
        {
            if(!IsSimulated(dependency))
            {
                return dependency;
            }
            return dependency with
            {
                PredecessorCompletedAt = this.finished[dependency.PredecessorId],
            };
        }
    }

    /// <summary>Returns the program with the quota reduced by what is already planned and with its current bonus.</summary>
    /// <param name="program">Program at the start of the horizon.</param>
    /// <param name="bonuses">Fairness bonus by program.</param>
    /// <returns>The program with the quota reduced by what is already planned and with its current bonus.</returns>
    private PlanningProgram Charge(PlanningProgram program, IReadOnlyDictionary<int, int> bonuses)
    {
        return program with
        {
            RemainingMinutes = program.RemainingMinutes - this.plannedMinutes.GetValueOrDefault(program.Id),
            FairnessBonus = bonuses.GetValueOrDefault(program.Id),
        };
    }

    /// <summary>Returns the data of a night as it will look after the previous nights.</summary>
    /// <param name="night">Night of the horizon.</param>
    /// <param name="bonuses">Fairness bonus by program.</param>
    /// <returns>The data of a night as it will look after the previous nights.</returns>
    private PlanningSnapshot Simulate(ForecastNight night, IReadOnlyDictionary<int, int> bonuses)
    {
        HashSet<int> own = (night.Published ?? []).Select(a => a.BlockId).ToHashSet();
        HashSet<string> available = night.Snapshot.Telescopes.SelectMany(t => t.InstalledInstruments).SelectMany(i => i.Capabilities).ToHashSet();
        return night.Snapshot with
        {
            Programs = night.Snapshot.Programs.Select(p => Charge(p, bonuses)).ToList(),
            Blocks = night.Snapshot.Blocks.Where(IsConsidered).Select(WithFinishedPredecessors).ToList(),
        };

        bool IsConsidered(PlanningBlock block)
        {
            return own.Contains(block.Id) || (IsCandidate(block) && block.RequiredCapabilities.All(available.Contains));
        }
    }

    /// <summary>Plans one night or fills the free time of its published plan.</summary>
    /// <param name="night">Night of the horizon.</param>
    /// <param name="bonuses">Fairness bonus by program.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The night with its published and added assignments.</returns>
    private ForecastNightPlan Plan(ForecastNight night, IReadOnlyDictionary<int, int> bonuses, CancellationToken cancellationToken)
    {
        PlanningSnapshot snapshot = Simulate(night, bonuses);
        if(night.Published is IReadOnlyList<DraftAssignment> published)
        {
            NightRefill refill = NightReplanner.Fill(new PublishedNight(snapshot, published), cancellationToken);
            return new ForecastNightPlan(night.SiteId, snapshot.NightDate, published, refill.Added, refill.PlanValueAfter);
        }
        NightConditions conditions = new(snapshot);
        PlanState plan = new(conditions);
        this.strategy.Fill(plan, new PlacementSearch(RuleSet.Standard, plan), cancellationToken);
        IReadOnlyList<PlannedAssignment> assignments = plan.Assignments;
        return new ForecastNightPlan(
            SiteId: night.SiteId,
            NightDate: snapshot.NightDate,
            Published: null,
            Added: assignments.Select(conditions.ToDraft).ToList(),
            PlanValue: conditions.PlanValueOf(assignments)
        );
    }

    /// <summary>Remembers the assignments for the next nights and adds their minutes to the given totals.</summary>
    /// <param name="assignments">Assignments of the night to record.</param>
    /// <param name="minutes">Minutes by program to which the assignments are added.</param>
    private void Record(IReadOnlyList<DraftAssignment> assignments, Dictionary<int, int> minutes)
    {
        foreach(DraftAssignment assignment in assignments)
        {
            PlanningBlock block = this.blocks[assignment.BlockId];
            this.taken.Add(block.Id);
            this.finished[block.Id] = assignment.End;
            if(block.ProgramId is int programId)
            {
                minutes[programId] = minutes.GetValueOrDefault(programId) + block.DurationMinutes;
                this.shares.Add(programId, block.DurationMinutes);
            }
        }
    }

    /// <summary>Returns the current bonuses of the programs; empty when fairness is off.</summary>
    /// <returns>The current bonuses of the programs; empty when fairness is off.</returns>
    private Dictionary<int, int> CalculateBonuses()
    {
        if(!this.input.Fairness)
        {
            return [];
        }
        return this.input.Programs.ToDictionary(p => p.Id, p => this.shares.BonusOf(p.Id));
    }

    /// <summary>Tells whether the last chance to observe an unplanned block is within the horizon.</summary>
    /// <param name="block">Block to check.</param>
    /// <param name="horizonEnd">End of the forecast horizon, UTC.</param>
    /// <returns><c>true</c> if the last chance to observe an unplanned block is within the horizon; otherwise, <c>false</c>.</returns>
    private bool IsAtRisk(PlanningBlock block, DateTimeOffset horizonEnd)
    {
        if(this.taken.Contains(block.Id))
        {
            return false;
        }
        if(block.Nights is not null)
        {
            return block.Nights.Last >= this.input.From && block.Nights.Last <= this.input.To;
        }
        DateTimeOffset horizonStart = new(this.input.From, TimeOnly.MinValue, TimeSpan.Zero);
        return block.LatestStart >= horizonStart && block.LatestStart >= this.input.Now && block.LatestStart <= horizonEnd;
    }

    /// <summary>Returns the totals of one program.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="pendingMinutes">Minutes of the blocks of the program that waited at the start of the horizon.</param>
    /// <returns>The totals of one program.</returns>
    private ProgramForecast ForecastOf(int programId, int pendingMinutes)
    {
        int planned = this.plannedMinutes.GetValueOrDefault(programId);
        decimal? completion = null;
        if(pendingMinutes != 0)
        {
            completion = 100m * planned / pendingMinutes;
        }
        return new ProgramForecast(
            ProgramId: programId,
            PublishedMinutes: this.publishedMinutes.GetValueOrDefault(programId),
            PlannedMinutes: planned,
            PendingDemandMinutes: pendingMinutes,
            CompletionPercent: completion,
            TargetShare: this.shares.TargetOf(programId),
            ActualShare: this.shares.ActualOf(programId)
        );
    }

    /// <summary>Plans the nights in the order of their dates and returns them one by one.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The planned nights in the order of their dates.</returns>
    public IEnumerable<ForecastNightPlan> Run(CancellationToken cancellationToken)
    {
        IEnumerable<IGrouping<DateOnly, ForecastNight>> dates = this.input.Nights.GroupBy(n => n.Snapshot.NightDate).OrderBy(g => g.Key);
        foreach(IGrouping<DateOnly, ForecastNight> date in dates)
        {
            this.series.Expire(this.demand.Where(b => !this.taken.Contains(b.Id)), date.Key);

            //The sites share one bonus within a date: their nights overlap, so none of them is over when the next one begins.
            Dictionary<int, int> bonuses = CalculateBonuses();
            IEnumerable<ForecastNight> ordered = date.OrderBy(n => n.Snapshot.Night.Start).ThenBy(n => n.SiteId);
            foreach(ForecastNight night in ordered)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ForecastNightPlan plan = Plan(night, bonuses, cancellationToken);
                Record(plan.Published ?? [], this.publishedMinutes);
                Record(plan.Added, this.plannedMinutes);
                this.planValue += plan.PlanValue;
                yield return plan;
            }
        }
    }

    /// <summary>Returns the totals; has to be called after all the nights are planned.</summary>
    /// <returns>The totals of the forecast.</returns>
    public ForecastSummary Summarize()
    {
        ILookup<int, int> pending = this.demand.ToLookup(b => b.ProgramId!.Value, b => b.DurationMinutes);
        DateTimeOffset horizonEnd = this.input.Nights.Max(n => n.Snapshot.Night.End);
        return new ForecastSummary(
            PlanValue: this.planValue,
            MaxShareDeviation: this.shares.MaxDeviation,
            Programs: this.input.Programs.OrderBy(p => p.Id).Select(p => ForecastOf(p.Id, pending[p.Id].Sum())).ToList(),
            AtRisk: this.demand.Where(b => IsAtRisk(b, horizonEnd)).Select(
                b => new BlockAtRisk(b.Id, b.ProgramId!.Value, b.LatestStart, b.SeriesId, b.Nights?.Last)
            ).ToList()
        );
    }
}