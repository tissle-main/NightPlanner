using System.Globalization;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Domain.Nights;

/// <summary>Observing night of a site with the instruments installed for it.</summary>
/// <remarks>The night can cross midnight UTC.</remarks>
public sealed class Night
{
    #region Static
    /// <summary>Returns the date of a night: the local date of the site at the moment the night starts.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="start">Start of the night, UTC.</param>
    /// <returns>The date of the night.</returns>
    public static DateOnly DateOf(Site site, DateTimeOffset start)
    {
        TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById(site.TimeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, timeZone).DateTime);
    }
    #endregion

    #region Instance
    /// <summary>Instruments installed for the night.</summary>
    private readonly List<InstrumentInstallation> installations = [];

    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Site the night belongs to.</summary>
    public int SiteId { get; private set; }

    /// <summary>Local date on which the night starts.</summary>
    public DateOnly Date { get; private set; }

    /// <summary>Start of the night, UTC.</summary>
    public DateTimeOffset Start { get; private set; }

    /// <summary>End of the night, UTC, exclusive.</summary>
    public DateTimeOffset End { get; private set; }

    /// <summary>Time of the night as an interval.</summary>
    public TimeInterval Interval
    {
        get => new(Start, End);
    }

    /// <summary>Instruments installed for the night.</summary>
    public IReadOnlyList<InstrumentInstallation> Installations
    {
        get => this.installations;
    }

    private Night()
    {
        //EF Core needs this constructor: the public one takes a site, which is not a column.
    }

    /// <summary>Creates a night without installed instruments and derives its date from the time zone of the site.</summary>
    /// <param name="site">Site of the night.</param>
    /// <param name="start">Start of the night, UTC.</param>
    /// <param name="end">End of the night, UTC, exclusive.</param>
    /// <exception cref="DomainException">A bound is not a whole UTC minute, or the end is not after the start.</exception>
    public Night(Site site, DateTimeOffset start, DateTimeOffset end)
    {
        SiteId = site.Id;
        Start = Guard.UtcMinute(start, nameof(start));
        End = Guard.IntervalEnd(start, end);
        Date = DateOf(site, Start);
    }

    /// <summary>Installs an instrument on a free port of a compatible telescope of the same site.</summary>
    /// <param name="instrument">Instrument to install.</param>
    /// <param name="telescope">Telescope to install the instrument on.</param>
    /// <exception cref="DomainException">
    /// The telescope is at another site, is not compatible or has no free port, or the instrument is already installed.
    /// </exception>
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

    /// <summary>Replaces the whole set of installed instruments.</summary>
    /// <param name="configuration">Pairs of an instrument and its telescope that have to be installed.</param>
    /// <exception cref="DomainException">An installation is not possible for the reasons given in <see cref="Install" />.</exception>
    /// <remarks>An invalid configuration changes nothing.</remarks>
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

    /// <summary>Throws when the night has not started yet.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The night has not started yet.</exception>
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

    /// <summary>Throws when the night has already ended.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The night has already ended.</exception>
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

    /// <summary>Tells whether the instrument is installed on any telescope.</summary>
    /// <param name="instrumentId">Identifier of the instrument.</param>
    /// <returns><c>true</c> if the instrument is installed on any telescope; otherwise, <c>false</c>.</returns>
    public bool IsInstalled(int instrumentId)
    {
        return this.installations.Exists(i => i.InstrumentId == instrumentId);
    }

    /// <summary>Counts the instruments installed on the telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>Number of the instruments installed on the telescope.</returns>
    public int CountInstalledOn(int telescopeId)
    {
        return this.installations.Count(i => i.TelescopeId == telescopeId);
    }
    #endregion
}