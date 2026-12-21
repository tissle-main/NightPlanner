namespace NightPlanner.Domain.Sites;

public sealed class InstrumentCompatibility(int telescopeId)
{
    public int TelescopeId { get; private set; } = telescopeId;
}