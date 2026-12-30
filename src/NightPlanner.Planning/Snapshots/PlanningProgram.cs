using NightPlanner.Domain.Programs;

namespace NightPlanner.Planning.Snapshots;

/// <summary>Program as the planning sees it.</summary>
/// <param name="Id">Identifier of the program.</param>
/// <param name="Category">Scientific priority.</param>
/// <param name="RemainingMinutes">Minutes that can still be planned.</param>
public sealed record PlanningProgram(int Id, ProgramCategory Category, int RemainingMinutes)
{
    /// <summary>Extra points for the blocks of a program that lags behind its share.</summary>
    public int FairnessBonus { get; init; }
}