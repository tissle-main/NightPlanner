namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

internal sealed record WithdrawalResponse(int ObId, IReadOnlyList<int> Cancelled, IReadOnlyList<ReleasedMinutesResponse> ReleasedMinutes);