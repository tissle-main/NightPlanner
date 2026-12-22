using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Strategies;

internal sealed record Swap(PlannedAssignment Added, IReadOnlyList<PlannedAssignment> Displaced, int DisplacedValue);