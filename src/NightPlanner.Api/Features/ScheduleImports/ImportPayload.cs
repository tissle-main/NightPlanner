namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Parameters of an import job.</summary>
/// <param name="Policy">Name of the policy for conflicts.</param>
/// <param name="Limit">Largest number of items in each list of the report.</param>
internal sealed record ImportPayload(string Policy, int Limit);