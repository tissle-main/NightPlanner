namespace NightPlanner.Domain.Nights;

/// <summary>Instrument installed on a telescope for one night.</summary>
/// <param name="telescopeId">Telescope that carries the instrument.</param>
/// <param name="instrumentId">Installed instrument.</param>
public sealed class InstrumentInstallation(int telescopeId, int instrumentId)
{
    /// <summary>Telescope that carries the instrument.</summary>
    public int TelescopeId { get; private set; } = telescopeId;

    /// <summary>Installed instrument.</summary>
    public int InstrumentId { get; private set; } = instrumentId;

    /// <summary>Moves the instrument to another telescope.</summary>
    /// <param name="telescopeId">New telescope.</param>
    internal void MoveTo(int telescopeId)
    {
        TelescopeId = telescopeId;
    }
}