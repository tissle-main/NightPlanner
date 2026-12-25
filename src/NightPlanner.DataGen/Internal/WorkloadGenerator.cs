using System.Globalization;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

internal static class WorkloadGenerator
{
    private const int ChainLength = 5;
    private const int DiamondSize = 4;
    private const int ExhaustedProgramEvery = 5;
    private const int SubmissionDays = 60;
    private const int HardCaseKinds = 4;
    private const int SiteSpecificPercent = 92;
    private const int MoonLimitPercent = 15;

    private static IReadOnlyList<string> Requirements(Instrument instrument, DataRandom random)
    {
        string kind = instrument.Capabilities.First(c => !c.Contains(':', StringComparison.Ordinal));
        List<string> parameters = instrument.Capabilities.Where(c => c.Contains(':', StringComparison.Ordinal)).ToList();
        if(random.Chance(SiteSpecificPercent))
        {
            return [kind, random.Pick(parameters)];
        }
        return [kind];
    }
    private static int PendingDuration(ScaleProfile profile, DataRandom random)
    {
        if(profile.PublishedPlanNights == 0)
        {
            return 5 * random.Between(12, 72);
        }
        int share = random.Next(100);
        if(share < 70)
        {
            return 5 * random.Between(1, 18);
        }
        if(share < 92)
        {
            return 5 * random.Between(18, 36);
        }
        return 5 * random.Between(36, 96);
    }
    private static BlockDraft SlotDraft(Slot slot, int programs, DataRandom random)
    {
        bool timeCritical = random.Chance(8);
        return new BlockDraft(
            ProgramIndex: random.Next(programs),
            TargetId: slot.TargetId,
            DurationMinutes: (int)(slot.End - slot.Start).TotalMinutes,
            Capabilities: Requirements(slot.Instrument, random),
            MaxCloudCover: slot.MaxCloudCover,
            MaxSeeing: slot.MaxSeeing,
            EarliestStart: timeCritical ? EarliestAround() : null,
            LatestStart: timeCritical ? LatestAround() : null,
            SubmittedAt: slot.Context.PublishedAt.AddMinutes(-random.Between(1, SubmissionDays * 1440))
        );

        DateTimeOffset EarliestAround()
        {
            return slot.Start.AddMinutes(-random.Between(0, 120));
        }

        DateTimeOffset LatestAround()
        {
            return slot.Start.AddMinutes(random.Between(0, 120));
        }
    }
    private static BlockDraft PendingDraft(ScaleProfile profile, Catalog catalog, NightSchedule schedule, DateTimeOffset now, DataRandom random)
    {
        DateTimeOffset? earliestStart = null;
        DateTimeOffset? latestStart = null;
        if(random.Chance(10))
        {
            List<NightContext> upcoming = schedule.Nights.Where(n => n.Index >= profile.PastNights).ToList();
            NightContext night = random.Pick(upcoming);
            earliestStart = night.Night.Start.AddMinutes(random.Between(0, night.Minutes / 2));
            latestStart = earliestStart.Value.AddMinutes(random.Between(30, 120));
        }
        return new BlockDraft(
            ProgramIndex: random.Next(profile.Programs),
            TargetId: random.Between(catalog.NeverVisible.Count + catalog.ShortVisible.Count + 1, catalog.Targets.Count),
            DurationMinutes: PendingDuration(profile, random),
            Capabilities: Requirements(random.Pick(catalog.Instruments), random),
            MaxCloudCover: random.Between(20, 90),
            MaxSeeing: random.Between(90, 250) / 100m,
            EarliestStart: earliestStart,
            LatestStart: latestStart,
            SubmittedAt: now.AddMinutes(-random.Between(1, SubmissionDays * 1440))
        );
    }
    private static BlockDraft MakeImpossible(BlockDraft draft, int kind, Catalog catalog, GenerationOptions options)
    {
        DateTimeOffset daytime = new(options.Date, new TimeOnly(17, 0), TimeSpan.Zero);
        return kind switch
        {
            0 => draft with
            {
                TargetId = catalog.NeverVisible.Min(),
            },
            1 => draft with
            {
                TargetId = catalog.ShortVisible.Min(),
                DurationMinutes = ObservationBlock.MaxDurationMinutes,
            },
            2 => draft with
            {
                EarliestStart = daytime,
                LatestStart = daytime.AddMinutes(30),
            },
            _ => draft with
            {
                MaxCloudCover = 0m,
                MaxSeeing = 0.1m,
            },
        };
    }
    private static BlockDraft LimitMoon(BlockDraft draft, DataRandom random)
    {
        if(!random.Chance(MoonLimitPercent))
        {
            return draft;
        }
        int kind = random.Next(3);
        return draft with
        {
            MaxMoonIllumination = kind == 0 ? null : random.Between(10, 70),
            MinMoonDistanceDeg = kind == 1 ? null : random.Between(20, 90),
        };
    }
    private static void AddDependencies(IReadOnlyList<ObservationBlock> blocks, int slotCount, int pendingStart, DataRandom random)
    {
        ILookup<int, ObservationBlock> pending = blocks.Skip(pendingStart).ToLookup(b => b.ProgramId!.Value);
        ILookup<int, ObservationBlock> slotBlocks = blocks.Take(slotCount).ToLookup(b => b.ProgramId!.Value);
        foreach(IGrouping<int, ObservationBlock> program in pending)
        {
            //Every edge goes from a smaller id to a larger one, so the graph has no cycles.
            List<ObservationBlock> own = program.ToList();
            if(own.Count >= ChainLength)
            {
                for(int i = 1; i < ChainLength; i++)
                {
                    Depend(own[i], own[i - 1]);
                }
            }
            if(own.Count >= ChainLength + DiamondSize)
            {
                ObservationBlock top = own[ChainLength];
                Depend(own[ChainLength + 1], top);
                Depend(own[ChainLength + 2], top);
                Depend(own[ChainLength + 3], own[ChainLength + 1], own[ChainLength + 2]);
            }
            for(int i = ChainLength + DiamondSize; i < own.Count; i++)
            {
                if(random.Chance(5))
                {
                    Depend(own[i], own[random.Next(i)]);
                }
            }
            ObservationBlock? observed = slotBlocks[program.Key].FirstOrDefault();
            if(observed is not null)
            {
                if(own.Count > 0)
                {
                    ObservationBlock last = own[^1];
                    if(last.Dependencies.Count == 0)
                    {
                        Depend(last, observed);
                    }
                }
            }
        }

        void Depend(ObservationBlock block, params ObservationBlock[] predecessors)
        {
            block.ReplaceDependencies(predecessors.Select(p => new Predecessor(p, random.Between(0, 60))));
        }
    }
    public static Workload Generate(
        ScaleProfile profile,
        Catalog catalog,
        NightSchedule schedule,
        IReadOnlyList<Slot> slots,
        GenerationOptions options
    )
    {
        DataRandom random = new(options.Seed, "workload");
        List<BlockDraft> drafts = slots.Select(s => SlotDraft(s, profile.Programs, random)).ToList();
        int hardCases = HardCaseKinds * Math.Max(1, profile.ObservationBlocks / 400);
        while(drafts.Count < profile.ObservationBlocks)
        {
            BlockDraft draft = PendingDraft(profile, catalog, schedule, options.Now, random);
            int number = drafts.Count - slots.Count;
            drafts.Add(number < hardCases ? MakeImpossible(draft, number % HardCaseKinds, catalog, options) : draft);
        }

        //A stream of its own, so that the limits do not change the rest of the data. The blocks of the generated plans have none.
        DataRandom moonRandom = new(options.Seed, "moon-limits");
        for(int i = slots.Count; i < drafts.Count; i++)
        {
            drafts[i] = LimitMoon(drafts[i], moonRandom);
        }
        int[] committed = new int[profile.Programs];
        int[] pending = new int[profile.Programs];
        for(int i = 0; i < drafts.Count; i++)
        {
            int[] totals = i < slots.Count ? committed : pending;
            totals[drafts[i].ProgramIndex] += drafts[i].DurationMinutes;
        }
        List<ScienceProgram> programs = [];
        for(int p = 0; p < profile.Programs; p++)
        {
            bool exhausted = p % ExhaustedProgramEvery == ExhaustedProgramEvery - 1;
            int spare;
            if(exhausted)
            {
                spare = random.Between(0, 25);
            }
            else
            {
                spare = pending[p] * random.Between(20, 60) / 100 + 600;
            }
            programs.Add(new ScienceProgram(
                name: string.Create(CultureInfo.InvariantCulture, $"Program {p + 1:D3}"),
                category: (ProgramCategory)(p % 3),
                principalInvestigatorId: string.Create(CultureInfo.InvariantCulture, $"pi-{p % profile.PrincipalInvestigators + 1:D2}"),
                allocatedMinutes: committed[p] + spare
            )
            {
                Id = p + 1,
            });
        }

        List<ObservationBlock> blocks = drafts.Select(
            selector: static ObservationBlock(BlockDraft d, int index) =>
            {
                return new ObservationBlock(
                    programId: d.ProgramIndex + 1,
                    targetId: d.TargetId,
                    durationMinutes: d.DurationMinutes,
                    requiredCapabilities: d.Capabilities,
                    maxCloudCover: d.MaxCloudCover,
                    maxSeeing: d.MaxSeeing,
                    earliestStart: d.EarliestStart,
                    latestStart: d.LatestStart,
                    submittedAt: d.SubmittedAt,
                    maxMoonIllumination: d.MaxMoonIllumination,
                    minMoonDistanceDeg: d.MinMoonDistanceDeg
                )
                {
                    Id = index + 1,
                };
            }
        ).ToList();

        AddDependencies(blocks, slots.Count, Math.Min(blocks.Count, slots.Count + hardCases), random);

        for(int i = 0; i < slots.Count; i++)
        {
            ObservationBlock block = blocks[i];
            ScienceProgram program = programs[block.ProgramId!.Value - 1];
            block.Schedule(program);
            if(slots[i].Context.Stage == PlanStage.Completed)
            {
                block.Start(slots[i].Start);
                block.Complete(program, slots[i].End);
            }
        }
        return new Workload(programs, blocks);
    }
}