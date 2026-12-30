namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Record with errors.</summary>
/// <param name="Index">Zero-based position in the file.</param>
/// <param name="BlockId">Block named in the record, if any.</param>
/// <param name="Errors">Codes of the errors.</param>
public sealed record InvalidRecord(int Index, long? BlockId, IReadOnlyList<string> Errors);