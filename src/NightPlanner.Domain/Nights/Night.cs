using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Nights;

/// <summary>Observing night of a site and the instruments installed on its telescopes for that night.</summary>
/// <remarks>
/// Identified by the site and the local date the night starts on in the site's time zone, so "the night of 14 March"
/// means the same as for people at the observatory. Start and end are UTC; the night may cross midnight UTC.
/// </remarks>
public sealed class Night
{
    #region Static
    /// <summary>Returns the local date, in the site's time zone, of the moment the night starts.</summary>
    public static DateOnly DateOf(Site site, DateTimeOffset start)
    {
        TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById(site.TimeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, timeZone).DateTime);
    }
    #endregion

    #region Instance
    private readonly List<InstrumentInstallation> installations = [];

    public int Id { get; private set; }
    public int SiteId { get; private set; }
    public DateOnly Date { get; private set; }
    public DateTimeOffset Start { get; private set; }
    public DateTimeOffset End { get; private set; }
    public TimeInterval Interval
    {
        get => new(Start, End);
    }
    public IReadOnlyList<InstrumentInstallation> Installations
    {
        get => this.installations;
    }

    /// <remarks>For EF Core: the public constructor needs the site to derive the date, which is not a column.</remarks>
    private Night()
    {
    }
    public Night(Site site, DateTimeOffset start, DateTimeOffset end)
    {
        SiteId = site.Id;
        Start = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
        Date = DateOf(site, Start);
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
    #endregion
}