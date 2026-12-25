using NightPlanner.Domain.Programs;

namespace NightPlanner.Planning.Scoring;

public static class ObservationScore
{
    private const int WaitingNightWeight = 2;
    private const int MaxWaitingBonus = 30;
    private const int TimeCriticalBonus = 50;
    private const decimal MinutesPerHour = 60m;

    private static int CategoryWeight(ProgramCategory category)
    {
        return category switch
        {
            ProgramCategory.A => 100,
            ProgramCategory.B => 60,
            ProgramCategory.C => 30,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown program category."),
        };
    }
    public static int Of(ProgramCategory category, bool timeCritical, DateOnly submittedOn, DateOnly nightDate)
    {
        int waitingNights = Math.Max(0, nightDate.DayNumber - submittedOn.DayNumber);
        int waitingBonus = Math.Min(WaitingNightWeight * waitingNights, MaxWaitingBonus);
        return CategoryWeight(category) + waitingBonus + (timeCritical ? TimeCriticalBonus : 0);
    }
    public static decimal PlanValue(IEnumerable<(int Score, int DurationMinutes)> blocks)
    {
        //Whole score-minutes are summed first, so the total does not depend on the order of the blocks.
        long scoreMinutes = blocks.Sum(b => (long)b.Score * b.DurationMinutes);
        return ValueOf(scoreMinutes);
    }
    public static decimal ValueOf(long scoreMinutes)
    {
        return scoreMinutes / MinutesPerHour;
    }
}