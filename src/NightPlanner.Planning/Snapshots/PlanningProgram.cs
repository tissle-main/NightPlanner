using NightPlanner.Domain.Programs;

namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningProgram(int Id, ProgramCategory Category, int RemainingMinutes);