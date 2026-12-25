using NightPlanner.Planning.Scoring;

namespace NightPlanner.Planning.Configuration;

public sealed record ConfigurationPair(int TelescopeId, int InstrumentId, long ScoreMinutes)
{
    public decimal Value
    {
        get => ObservationScore.ValueOf(ScoreMinutes);
    }
}