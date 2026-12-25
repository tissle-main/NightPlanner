using System.Globalization;
using CsCheck;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Snapshots;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Consortium;

public sealed class ConsortiumPlannerTests
{
    #region Static
    private const int Threads = 4;

    private static Task<IReadOnlyList<SiteDraft>> BuildAsync(
        IReadOnlyList<SiteSnapshot> sites,
        string strategy = PlanningStrategies.Default,
        bool optimizeOrder = false,
        int threads = Threads,
        CancellationToken cancellationToken = default
    )
    {
        return ConsortiumPlanner.BuildAsync(sites, strategy, optimizeOrder, threads, cancellationToken);
    }
    private static string Describe(NightPlanDraft draft)
    {
        IEnumerable<string> assignments = draft.Assignments.Select(
            a => string.Create(CultureInfo.InvariantCulture, $"{a.BlockId}@{a.TelescopeId}/{a.InstrumentId}:{a.Start:HH:mm}-{a.End:HH:mm}")
        );
        IEnumerable<string> unscheduled = draft.Unscheduled.Select(u => $"{u.BlockId}={u.Reason}");
        return $"{string.Join(' ', assignments.Concat(unscheduled))} {draft.PlanValue} {draft.Optimization}";
    }
    private static string Describe(IReadOnlyList<SiteDraft> drafts)
    {
        return string.Join('\n', drafts.Select(d => $"{d.SiteId}: {Describe(d.Draft)}"));
    }
    private static PlanningSnapshot SeenBySite(PlanningSnapshot snapshot, SiteDraft own, IReadOnlyList<SiteDraft> all)
    {
        //What is left for the site when the plans of the others are already counted.
        HashSet<int> taken = all.Where(d => d != own).SelectMany(d => d.Draft.Assignments).Select(a => a.BlockId).ToHashSet();
        return snapshot with
        {
            Blocks = snapshot.Blocks.Where(b => !taken.Contains(b.Id)).ToList(),
            Programs = snapshot.Programs.Select(Charge).ToList(),
        };

        PlanningProgram Charge(PlanningProgram program)
        {
            int charged = snapshot.Blocks.Where(b => taken.Contains(b.Id) && b.ProgramId == program.Id).Sum(b => b.DurationMinutes);
            return program with
            {
                RemainingMinutes = program.RemainingMinutes - charged,
            };
        }
    }
    private static bool IsValid(IReadOnlyList<SiteSnapshot> sites, IReadOnlyList<SiteDraft> drafts)
    {
        List<int> planned = drafts.SelectMany(d => d.Draft.Assignments).Select(a => a.BlockId).ToList();
        return planned.Distinct().Count() == planned.Count && sites.Zip(drafts).All(p => IsSiteValid(p.First, p.Second));

        bool IsSiteValid(SiteSnapshot site, SiteDraft draft)
        {
            PlanningSnapshot seen = SeenBySite(site.Snapshot, draft, drafts);
            IReadOnlyList<DraftAssignment> plan = draft.Draft.Assignments;
            HashSet<int> own = plan.Select(a => a.BlockId).ToHashSet();
            bool full = seen.Blocks.Where(b => !own.Contains(b.Id)).All(b => !PlanOracle.CanAdd(seen, b, plan));
            bool complete = plan.Count + draft.Draft.Unscheduled.Count == seen.Blocks.Count;
            return site.SiteId == draft.SiteId && full && complete && PlanOracle.IsValid(seen, plan);
        }
    }
    private static SiteSnapshot Site(int id, int remainingMinutes, params PlanningBlock[] blocks)
    {
        PlanningSnapshot snapshot = Nights.Snapshot(blocks);
        return new SiteSnapshot(id, snapshot with
        {
            Telescopes =
            [
                snapshot.Telescopes[0] with
                {
                    Id = id,
                },
            ],
            Programs =
            [
                snapshot.Programs[0] with
                {
                    RemainingMinutes = remainingMinutes,
                },
            ],
        });
    }
    public static IEnumerable<(string Strategy, bool OptimizeOrder)> Variants()
    {
        return PlanningStrategies.Names.SelectMany(BothOrders);

        static IEnumerable<(string Strategy, bool OptimizeOrder)> BothOrders(string strategy)
        {
            return [(strategy, false), (strategy, true)];
        }
    }
    #endregion

    #region Instance
    [Test]
    [MethodDataSource(nameof(Variants))]
    public async Task Build_FollowsAllRulesAndSharedQuotas(string strategy, bool optimizeOrder)
    {
        //Act //Assert
        await RandomConsortiums.Snapshots.SampleAsync(async sites =>
        {
            return IsValid(sites, await BuildAsync(sites, strategy, optimizeOrder));
        }, iter: 1_000);
    }

    [Test]
    [MethodDataSource(nameof(Variants))]
    public async Task Build_DoesNotDependOnThreadsAndOrderOfSites(string strategy, bool optimizeOrder)
    {
        //Act //Assert
        await RandomConsortiums.Snapshots.SampleAsync(async sites =>
        {
            string sequential = Describe(await BuildAsync(sites, strategy, optimizeOrder, threads: 1));
            string parallel = Describe(await BuildAsync(sites.Reverse().ToList(), strategy, optimizeOrder));
            return sequential == parallel;
        }, iter: 1_000);
    }

    [Test]
    [MethodDataSource(nameof(Variants))]
    public async Task Build_PlansSingleSite_LikeOrdinaryDraft(string strategy, bool optimizeOrder)
    {
        //Act //Assert
        await RandomNights.Snapshots.SampleAsync(async snapshot =>
        {
            IReadOnlyList<SiteDraft> drafts = await BuildAsync([new SiteSnapshot(1, snapshot)], strategy, optimizeOrder);
            return Describe(drafts[0].Draft) == Describe(NightPlanBuilder.Build(snapshot, strategy, optimizeOrder, CancellationToken.None));
        }, iter: 1_000);
    }

    [Test]
    public async Task Build_GivesRestOfQuota_ThatNoShareCovers()
    {
        //Arrange: a block of either site needs the whole quota, so half of it is enough for none of them.
        SiteSnapshot[] sites =
        [
            Site(1, remainingMinutes: 60, Nights.Block(1), Nights.Block(2)),
            Site(2, remainingMinutes: 60, Nights.Block(1), Nights.Block(2)),
        ];

        //Act
        IReadOnlyList<SiteDraft> drafts = await BuildAsync(sites);

        //Assert
        await Assert.That(drafts.Sum(d => d.Draft.Assignments.Count)).IsEqualTo(1);
        await Assert.That(drafts[1].Draft.Unscheduled.Single().Reason).IsEqualTo("QUOTA_EXCEEDED");
    }

    [Test]
    [Arguments(1, 2)]
    [Arguments(2, 1)]
    public async Task Build_KeepsDependentBlock_WithItsPredecessor(int predecessorId, int dependentId)
    {
        //Arrange: both sites can observe both blocks.
        PlanningBlock dependent = Nights.Block(dependentId) with
        {
            Dependencies = [new PlanningDependency(predecessorId, LagMinutes: 0, PredecessorCompletedAt: null)],
        };
        SiteSnapshot[] sites =
        [
            Site(1, remainingMinutes: 600, Nights.Block(predecessorId), dependent),
            Site(2, remainingMinutes: 600, Nights.Block(predecessorId), dependent),
        ];

        //Act
        IReadOnlyList<SiteDraft> drafts = await BuildAsync(sites);

        //Assert
        await Assert.That(drafts.Max(d => d.Draft.Assignments.Count)).IsEqualTo(2);
    }

    [Test]
    [MethodDataSource(nameof(Variants))]
    public async Task Build_IsSameForAnyThreads_OnMediumData(string strategy, bool optimizeOrder)
    {
        //Arrange
        IReadOnlyList<SiteSnapshot> sites = MediumNight.Consortium(nightsAhead: 40);

        //Act
        IReadOnlyList<SiteDraft> sequential = await BuildAsync(sites, strategy, optimizeOrder, threads: 1);
        IReadOnlyList<SiteDraft> parallel = await BuildAsync(sites, strategy, optimizeOrder, threads: 3);

        //Assert
        await Assert.That(Describe(parallel)).IsEqualTo(Describe(sequential));
        await Assert.That(sequential.All(d => d.Draft.Assignments.Count > 3)).IsTrue();
        foreach((SiteSnapshot site, SiteDraft draft) in sites.Zip(sequential))
        {
            await Assert.That(PlanOracle.IsValid(SeenBySite(site.Snapshot, draft, sequential), draft.Draft.Assignments)).IsTrue();
        }
    }

    [Test]
    public async Task Build_Stops_WhenCancelled()
    {
        //Arrange
        using CancellationTokenSource source = new();
        await source.CancelAsync();

        //Act
        Task<IReadOnlyList<SiteDraft>> build = BuildAsync([Site(1, remainingMinutes: 600, Nights.Block(1))], cancellationToken: source.Token);

        //Assert
        await Assert.That(async Task() => await build).Throws<OperationCanceledException>();
    }
    #endregion
}