namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Owner of a block from the point of view of the current user.</summary>
/// <param name="ProgramId">Program of the block; null when there is no such block or it has no program.</param>
/// <param name="IsCurrentUser">Whether the current user leads the program.</param>
internal sealed record BlockOwner(int? ProgramId, bool IsCurrentUser);