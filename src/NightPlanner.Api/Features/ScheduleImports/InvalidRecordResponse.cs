namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Record with errors in a response.</summary>
/// <param name="Index">Zero-based position in the file.</param>
/// <param name="ObId">Block named in the record, if any.</param>
/// <param name="Errors">Codes of the errors.</param>
internal sealed record InvalidRecordResponse(int Index, long? ObId, IReadOnlyList<string> Errors);