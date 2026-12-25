using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Benchmarks;

internal static class ImportedSchedules
{
    private const int Seed = 42;
    private const int Telescopes = 8;
    private const int Instruments = 12;
    private const int MinutesPerRecord = 75;
    public const string Random = "random";
    public const string AllOverlap = "all-overlap";

    private static readonly DateTimeOffset Origin = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static ImportedAssignment[] Create(string schedule, int count)
    {
        Random random = new(Seed);
        return Enumerable.Range(0, count).Select(i => schedule == AllOverlap ? Overlapping(i) : Scattered(i)).ToArray();

        ImportedAssignment Scattered(int index)
        {
            //About as many minutes per telescope as its records need, so the number of overlaps grows linearly.
            DateTimeOffset start = Origin.AddMinutes(random.Next((count / Telescopes * MinutesPerRecord) + 1));
            return new ImportedAssignment(
                index: index,
                blockId: index,
                telescopeId: random.Next(Telescopes),
                instrumentId: random.Next(Instruments),
                start: start,
                end: start.AddMinutes(random.Next(5, 120))
            );
        }

        ImportedAssignment Overlapping(int index)
        {
            DateTimeOffset start = Origin.AddMinutes(random.Next(60));
            return new ImportedAssignment(index, index, telescopeId: index % 2, instrumentId: 0, start, start.AddMinutes(random.Next(60, 480)));
        }
    }
}