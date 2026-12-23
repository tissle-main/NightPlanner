namespace NightPlanner.Api.Features.ObservationBlocks;

internal sealed record BlockOwner(int? ProgramId, bool IsCurrentUser);