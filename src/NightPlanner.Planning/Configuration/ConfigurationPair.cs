using NightPlanner.Planning.Scoring;

namespace NightPlanner.Planning.Configuration;

/// <summary>Possible installation of an instrument with its value.</summary>
/// <param name="TelescopeId">Telescope to install the instrument on.</param>
/// <param name="InstrumentId">Instrument to install.</param>
/// <param name="ScoreMinutes">Value of the pair, in score-minutes; whole numbers keep comparisons exact.</param>
public sealed record ConfigurationPair(int TelescopeId, int InstrumentId, long ScoreMinutes)
{
    /// <summary>Value of the pair in the same units as the value of a plan.</summary>
    public decimal Value
    {
        get => ObservationScore.ValueOf(ScoreMinutes);
    }
}