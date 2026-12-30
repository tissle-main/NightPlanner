namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

/// <summary>Result of a withdrawal.</summary>
/// <param name="ObId">Withdrawn block.</param>
/// <param name="Cancelled">Dependent blocks cancelled together with it.</param>
/// <param name="ReleasedMinutes">Minutes returned to the quotas.</param>
internal sealed record WithdrawalResponse(int ObId, IReadOnlyList<int> Cancelled, IReadOnlyList<ReleasedMinutesResponse> ReleasedMinutes);