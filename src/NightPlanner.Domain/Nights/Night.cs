using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Nights;

/// <summary>Observing night of a site and the instruments installed on its telescopes for that night.</summary>
/// <remarks>Identified by the site and the UTC date the night starts on; the night may cross midnight UTC.</remarks>
public sealed class Night(int siteId, DateOnly date, DateTimeOffset start, DateTimeOffset end)
{
    private readonly List<InstrumentInstallation> installations = [];

    public int Id { get; private set; }
    public int SiteId { get; private set; } = siteId;
    public DateOnly Date { get; private set; } = date;
    public DateTimeOffset Start { get; private set; } = Guard.UtcMinute(start, nameof(start));
    public DateTimeOffset End { get; private set; } = Guard.IntervalEnd(start, end);
    public TimeInterval Interval
    {
        get => new(Start, End);
    }
    public IReadOnlyList<InstrumentInstallation> Installations
    {
        get => this.installations;
    }

    public void Install(Instrument instrument, Telescope telescope)
    {
        if(telescope.SiteId != SiteId)
        {
            throw new DomainException(ErrorCodes.TelescopeOtherSite, $"Telescope {telescope.Id} does not belong to site {SiteId}.");
        }
        if(!instrument.IsCompatibleWith(telescope.Id))
        {
            throw new DomainException(ErrorCodes.InstrumentIncompatible, $"Instrument {instrument.Id} is not compatible with telescope {telescope.Id}.");
        }
        if(IsInstalled(instrument.Id))
        {
            throw new DomainException(ErrorCodes.InstrumentAlreadyInstalled, $"Instrument {instrument.Id} is already installed this night.", DomainErrorKind.Conflict);
        }
        if(CountInstalledOn(telescope.Id) >= telescope.Ports)
        {
            throw new DomainException(ErrorCodes.TelescopePortsExhausted, $"Telescope {telescope.Id} has no free port this night.", DomainErrorKind.Conflict);
        }
        this.installations.Add(new InstrumentInstallation(telescope.Id, instrument.Id));
    }
    public bool IsInstalled(int instrumentId)
    {
        return this.installations.Exists(i => i.InstrumentId == instrumentId);
    }
    public int CountInstalledOn(int telescopeId)
    {
        return this.installations.Count(i => i.TelescopeId == telescopeId);
    }
}