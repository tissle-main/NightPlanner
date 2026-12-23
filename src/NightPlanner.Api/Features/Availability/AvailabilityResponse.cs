namespace NightPlanner.Api.Features.Availability;

internal sealed record AvailabilityResponse(IReadOnlyList<FreeIntervalResponse> Items);