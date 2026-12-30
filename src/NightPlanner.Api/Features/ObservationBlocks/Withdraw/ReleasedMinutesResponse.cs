namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

/// <summary>Minutes returned to a program.</summary>
/// <param name="ProgramId">Identifier of the program.</param>
/// <param name="Minutes">Number of minutes.</param>
internal sealed record ReleasedMinutesResponse(int ProgramId, int Minutes);