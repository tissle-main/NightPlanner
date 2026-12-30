using NightPlanner.Domain.Programs;

namespace NightPlanner.Planning.Scoring;

/// <summary>Score of a block and value of a plan.</summary>
public static class ObservationScore
{
    /// <summary>Points for each night of waiting.</summary>
    private const int WaitingNightWeight = 2;

    /// <summary>Largest number of points for waiting.</summary>
    private const int MaxWaitingBonus = 30;

    /// <summary>Points for a time-critical block.</summary>
    private const int TimeCriticalBonus = 50;

    /// <summary>Number of minutes in an hour.</summary>
    private const decimal MinutesPerHour = 60m;

    /// <summary>Returns the points for the category of the program.</summary>
    /// <param name="category">Scientific priority of the program.</param>
    /// <returns>The points for the category of the program.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The category is unknown.</exception>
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

    /// <summary>Returns the score of a block on the given night.</summary>
    /// <param name="category">Scientific priority of the program.</param>
    /// <param name="timeCritical">Whether the block can only be observed at a certain time or on certain nights.</param>
    /// <param name="submittedOn">Date when the block was submitted, by the local time of the site.</param>
    /// <param name="nightDate">Date of the night.</param>
    /// <returns>The score of a block on the given night.</returns>
    public static int Of(ProgramCategory category, bool timeCritical, DateOnly submittedOn, DateOnly nightDate)
    {
        int waitingNights = Math.Max(0, nightDate.DayNumber - submittedOn.DayNumber);
        int waitingBonus = Math.Min(WaitingNightWeight * waitingNights, MaxWaitingBonus);
        return CategoryWeight(category) + waitingBonus + (timeCritical ? TimeCriticalBonus : 0);
    }

    /// <summary>Returns the sum of the scores multiplied by the durations in hours.</summary>
    /// <param name="blocks">Score and duration of every planned block.</param>
    /// <returns>The sum of the scores multiplied by the durations in hours.</returns>
    public static decimal PlanValue(IEnumerable<(int Score, int DurationMinutes)> blocks)
    {
        //Whole score-minutes are summed first, so the total does not depend on the order of the blocks.
        long scoreMinutes = blocks.Sum(b => (long)b.Score * b.DurationMinutes);
        return ValueOf(scoreMinutes);
    }

    /// <summary>Converts score-minutes to the value of a plan.</summary>
    /// <param name="scoreMinutes">Sum of the scores multiplied by the durations in minutes.</param>
    /// <returns>The value in score-hours.</returns>
    public static decimal ValueOf(long scoreMinutes)
    {
        return scoreMinutes / MinutesPerHour;
    }
}