namespace NightPlanner.Domain.Sites;

/// <summary>Permission to install an instrument on a telescope.</summary>
/// <param name="telescopeId">Telescope on which the instrument is allowed.</param>
public sealed class InstrumentCompatibility(int telescopeId)
{
    /// <summary>Telescope on which the instrument is allowed.</summary>
    public int TelescopeId { get; private set; } = telescopeId;
}