using CsCheck;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class RandomNights
{
    private const int Hours = 4;
    private const int Targets = 3;
    private const int Programs = 2;

    private static readonly Gen<PlanningTelescope[]> Telescopes = Gen.Select(
        gen1: Gen.Int[0, 20].Array[2],
        gen2: Gen.Int[5, 30].Array[2],
        gen3: Gen.Int[0, 3].Array[2]
    ).Select(selector: static PlanningTelescope[](int[] changeOver, int[] rate, int[] settle) =>
    {
        PlanningInstrument[] first = [new PlanningInstrument(1, ["imaging"]), new PlanningInstrument(2, ["spectroscopy"])];
        return
        [
            new PlanningTelescope(1, changeOver[0], rate[0], settle[0], first),
            new PlanningTelescope(2, changeOver[1], rate[1], settle[1], [new PlanningInstrument(3, ["imaging", "spectroscopy"])]),
        ];
    });
    private static readonly Gen<PlanningTarget[]> Coordinates = Gen.Select(Gen.Int[0, 359], Gen.Int[-90, 90]).Array[Targets].Select(positions =>
    {
        return positions.Index().Select(p => new PlanningTarget(p.Index + 1, p.Item.Item1, p.Item.Item2)).ToArray();
    });
    private static readonly Gen<WeatherForecastHour?> Hour = Gen.Select(Gen.Int[0, 60], Gen.Int[50, 150], Gen.Int[0, 11]).Select(
        selector: static WeatherForecastHour?(int cloud, int seeing, int kind) =>
        {
            if(kind == 0)
            {
                return null;
            }
            decimal humidity = kind == 1 ? 86m : 85m;
            decimal windSpeed = kind == 2 ? 15.1m : 15m;
            return Nights.Hour(0, cloud, seeing / 100m, humidity, windSpeed);
        }
    );
    private static readonly Gen<(int Target, int Start, int Length)[]> Windows = Gen.Select(
        gen1: Gen.Int[1, Targets],
        gen2: Gen.Int[0, 200],
        gen3: Gen.Int[30, 240]
    ).Array[1, 5];

    public static Gen<PlanningSnapshot> Snapshots { get; } = Gen.Select(
        gen1: Telescopes,
        gen2: Hour.Array[Hours],
        gen3: Windows,
        gen4: Gen.Int[0, 300].Array[Programs],
        gen5: Gen.Int[0, 14].SelectMany(Blocks),
        gen6: Gen.Int[-60, 90],
        gen7: Coordinates
    ).Select(
        selector: static PlanningSnapshot(
            PlanningTelescope[] telescopes,
            WeatherForecastHour?[] hours,
            (int Target, int Start, int Length)[] windows,
            int[] quotas,
            PlanningBlock[] blocks,
            int now,
            PlanningTarget[] targets
        ) =>
        {
            //A short night with little time, so that every rule gets in the way of some blocks.
            return new PlanningSnapshot(
                NightDate: new DateOnly(2026, 3, 14),
                Night: new TimeInterval(Nights.Dusk, Nights.Dusk.AddHours(Hours)),
                Now: Nights.At(now),
                Telescopes: telescopes,
                Targets: targets,
                Weather: hours.Index().Where(h => h.Item is not null).Select(h => At(h.Index, h.Item!)).ToList(),
                VisibilityWindows: windows.Select(
                    w => new VisibilityWindow(w.Target, nightId: 1, Nights.At(w.Start), Nights.At(w.Start + w.Length))
                ).ToList(),
                Programs: quotas.Select(
                    selector: static PlanningProgram(int quota, int index) =>
                    {
                        return new PlanningProgram(index + 1, (ProgramCategory)index, quota);
                    }
                ).ToList(),
                Blocks: blocks
            );
        }
    );

    private static WeatherForecastHour At(int index, WeatherForecastHour hour)
    {
        return Nights.Hour(index, hour.CloudCover, hour.Seeing, hour.Humidity, hour.WindSpeed);
    }
    private static Gen<PlanningDependency[]> Dependencies(int id)
    {
        if(id == 1)
        {
            return Gen.Const(Array.Empty<PlanningDependency>());
        }
        Gen<PlanningDependency> dependency = Gen.Select(Gen.Int[1, id - 1], Gen.Int[0, 30], Gen.Int[-60, 120], Gen.Int[0, 3]).Select(
            selector: static PlanningDependency(int predecessor, int lag, int completed, int kind) =>
            {
                return new PlanningDependency(predecessor, lag, kind == 0 ? Nights.At(completed) : null);
            }
        );
        return dependency.Array[0, 1];
    }
    private static Gen<PlanningBlock> Block(int id)
    {
        return Gen.Select(
            gen1: Gen.Int[1, 18],
            gen2: Gen.Int[1, Programs],
            gen3: Gen.Int[1, Targets],
            gen4: Gen.Int[0, 2],
            gen5: Gen.Int[20, 60],
            gen6: Gen.Int[0, 600],
            gen7: Dependencies(id),
            gen8: Gen.Int[-1, 9]
        ).Select(
            selector: PlanningBlock(
                int duration,
                int program,
                int target,
                int capability,
                int cloud,
                int start,
                PlanningDependency[] predecessors,
                int nights
            ) =>
            {
                string required = capability == 0 ? "spectroscopy" : "imaging";
                PlanningBlock block = Nights.Block(id, duration * 5, program, required, target, predecessors);
                bool timeCritical = start <= 200;

                //Every tenth block is an instance of a series whose nights begin a day before, on or a day after this one.
                DateOnly first = new DateOnly(2026, 3, 14).AddDays(nights);
                DateOnly last = first.AddDays(1);
                return block with
                {
                    MaxCloudCover = cloud,
                    EarliestStart = timeCritical ? Nights.At(start) : null,
                    LatestStart = timeCritical ? Nights.At(start + 30) : null,
                    Nights = nights <= 1 ? new NightRange(first, last) : null,
                };
            }
        );
    }
    private static Gen<PlanningBlock[]> Blocks(int count)
    {
        Gen<PlanningBlock[]> blocks = Gen.Const(Array.Empty<PlanningBlock>());
        for(int id = 1; id <= count; id++)
        {
            Gen<PlanningBlock> next = Block(id);
            blocks = Gen.Select(
                gen1: blocks,
                gen2: next,
                selector: static PlanningBlock[](PlanningBlock[] previous, PlanningBlock block) =>
                {
                    return previous.Append(block).ToArray();
                }
            );
        }
        return blocks;
    }
}