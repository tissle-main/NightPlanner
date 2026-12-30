namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Block that occurs in a file more than once.</summary>
/// <param name="ObId">Repeated block.</param>
/// <param name="RecordCount">Number of its records.</param>
/// <param name="Records">Positions of the first records in the file.</param>
internal sealed record DuplicateResponse(int ObId, int RecordCount, IReadOnlyList<int> Records);