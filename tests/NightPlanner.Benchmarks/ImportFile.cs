using System.Globalization;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Benchmarks;

internal static class ImportFile
{
    private const int Count = 1_000_000;
    private const int FirstBlockId = 1_000_001;
    private const int Telescopes = 8;
    private const int MinutesPerRecord = 60;
    public const string Sequential = "sequential";

    private static readonly DateTimeOffset Origin = new(2005, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ImportedAssignment[] CreateSequential()
    {
        //Every record follows the previous one of its telescope, so all of them are kept, which is the most work for the database.
        return Enumerable.Range(0, Count).Select(i =>
        {
            DateTimeOffset start = Origin.AddMinutes((long)(i / Telescopes) * MinutesPerRecord);
            return new ImportedAssignment(i, i, i % Telescopes, i % Telescopes, start, start.AddMinutes(MinutesPerRecord - (i % 30)));
        }).ToArray();
    }
    private static ImportedAssignment[] CreateScattered(string schedule)
    {
        //Moved into the past: the records take 18 years, and only ended ones are imported.
        return ImportedSchedules.Create(schedule, Count).Select(
            a => new ImportedAssignment(a.Index, a.BlockId, a.TelescopeId, a.InstrumentId, a.Start.AddYears(-20), a.End.AddYears(-20))
        ).ToArray();
    }
    public static async Task WriteAsync(string path, string schedule)
    {
        ImportedAssignment[] assignments = schedule == Sequential ? CreateSequential() : CreateScattered(schedule);
        new Random(42).Shuffle(assignments);
        await using StreamWriter writer = new(path);

        //The medium data set has blocks below FirstBlockId; the ones of the file are added to the database for the measurement.
        for(int i = 0; i < assignments.Length; i++)
        {
            ImportedAssignment a = assignments[i];
            await writer.WriteAsync(i == 0 ? "[\n" : ",\n");
            string resources = string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"\"obId\": {FirstBlockId + a.BlockId}, \"telescopeId\": {a.TelescopeId + 1}, \"instrumentId\": {a.InstrumentId + 1}"
            );
            string interval = string.Create(
                provider: CultureInfo.InvariantCulture,
                handler: $"\"start\": \"{a.Start:yyyy-MM-ddTHH:mm:ssZ}\", \"end\": \"{a.End:yyyy-MM-ddTHH:mm:ssZ}\""
            );
            await writer.WriteAsync($"  {{ {resources}, {interval} }}");
        }
        await writer.WriteAsync("\n]");
    }
}