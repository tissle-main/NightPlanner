namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

/// <summary>Block to add to a plan by hand.</summary>
/// <param name="ObId">Observation block to add.</param>
/// <param name="TelescopeId">Telescope to use.</param>
/// <param name="InstrumentId">Instrument to use.</param>
/// <param name="Start">Start of the observation, UTC.</param>
internal sealed record AddedAssignment(int? ObId, int? TelescopeId, int? InstrumentId, DateTimeOffset? Start);