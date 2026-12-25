using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Nights;

public sealed class Night
{
    #region Static
    public static DateOnly DateOf(Site site, DateTimeOffset start)
    {
        TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById(site.TimeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, timeZone).DateTime);
    }
    #endregion

    #region Instance
    private readonly List<InstrumentInstallation> installations = [];

    public int Id { get; internal init; }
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

    private Night()
    {
        //EF Core needs this constructor: the public one takes a site, which is not a column.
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
            throw new DomainException(
                code: ErrorCodes.InstrumentIncompatible,
                message: $"Instrument {instrument.Id} is not compatible with telescope {telescope.Id}."
            );
        }
        if(IsInstalled(instrument.Id))
        {
            throw new DomainException(
                code: ErrorCodes.InstrumentAlreadyInstalled,
                message: $"Instrument {instrument.Id} is already installed this night.",
                kind: DomainErrorKind.Conflict
            );
        }
        if(CountInstalledOn(telescope.Id) >= telescope.Ports)
        {
            throw new DomainException(
                code: ErrorCodes.TelescopePortsExhausted,
                message: $"Telescope {telescope.Id} has no free port this night.",
                kind: DomainErrorKind.Conflict
            );
        }
        this.installations.Add(new InstrumentInstallation(telescope.Id, instrument.Id));
    }
    public void Reconfigure(IReadOnlyList<(Instrument Instrument, Telescope Telescope)> configuration)
    {
        //The whole configuration is checked on an empty night first, so a wrong one changes nothing.
        Night checkedNight = new()
        {
            SiteId = SiteId,
        };
        foreach((Instrument instrument, Telescope telescope) in configuration)
        {
            checkedNight.Install(instrument, telescope);
        }

        //An instrument that stays is moved, not installed again: the database identifies an installation by its instrument.
        Dictionary<int, InstrumentInstallation> current = this.installations.ToDictionary(i => i.InstrumentId);
        this.installations.RemoveAll(i => !checkedNight.IsInstalled(i.InstrumentId));
        foreach(InstrumentInstallation installation in checkedNight.installations)
        {
            if(current.TryGetValue(installation.InstrumentId, out InstrumentInstallation? existing))
            {
                existing.MoveTo(installation.TelescopeId);
                continue;
            }
            this.installations.Add(installation);
        }
    }
    public void RequireStarted(DateTimeOffset now)
    {
        if(now < Start)
        {
            throw new DomainException(
                code: ErrorCodes.NightNotStarted,
                message: string.Create(CultureInfo.InvariantCulture, $"The night of {Date:yyyy-MM-dd} at site {SiteId} has not started yet."),
                kind: DomainErrorKind.Conflict
            );
        }
    }
    public void RequireNotEnded(DateTimeOffset now)
    {
        if(now >= End)
        {
            throw new DomainException(
                code: ErrorCodes.NightEnded,
                message: string.Create(CultureInfo.InvariantCulture, $"The night of {Date:yyyy-MM-dd} at site {SiteId} has already ended."),
                kind: DomainErrorKind.Conflict
            );
        }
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