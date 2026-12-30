namespace NightPlanner.Planning;

/// <summary>Block that did not get into a plan.</summary>
/// <param name="BlockId">Block without a place.</param>
/// <param name="Reason">Code of the reason.</param>
public sealed record UnscheduledBlock(int BlockId, string Reason);