namespace NightPlanner.Api.Features.Availability;

/// <summary>Result of the search for free time.</summary>
/// <param name="Items">Free intervals.</param>
internal sealed record AvailabilityResponse(IReadOnlyList<FreeIntervalResponse> Items);