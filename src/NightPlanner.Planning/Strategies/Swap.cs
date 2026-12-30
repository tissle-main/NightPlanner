using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

/// <summary>Replacement of some assignments with a new one.</summary>
/// <param name="Added">New assignment.</param>
/// <param name="Displaced">Assignments that have to give way.</param>
/// <param name="DisplacedValue">Their total value, in score-minutes.</param>
internal sealed record Swap(PlannedAssignment Added, IReadOnlyList<PlannedAssignment> Displaced, int DisplacedValue);