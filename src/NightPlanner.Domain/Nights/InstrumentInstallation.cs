namespace NightPlanner.Domain.Nights;

public sealed class InstrumentInstallation(int telescopeId, int instrumentId)
{
    public int TelescopeId { get; private set; } = telescopeId;
    public int InstrumentId { get; private set; } = instrumentId;

    internal void MoveTo(int telescopeId)
    {
        TelescopeId = telescopeId;
    }
}