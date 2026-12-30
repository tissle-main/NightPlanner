namespace NightPlanner.Api.Features.Availability;

/// <summary>Free interval of a telescope.</summary>
/// <param name="SiteId">Site of the telescope.</param>
/// <param name="TelescopeId">Free telescope.</param>
/// <param name="InstrumentId">Suitable instrument installed on it.</param>
/// <param name="Start">Start of the interval, UTC.</param>
/// <param name="End">End of the interval, UTC, exclusive.</param>
internal sealed record FreeIntervalResponse(int SiteId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);