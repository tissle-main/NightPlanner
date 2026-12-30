using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

/// <summary>Instrument of a site that can be installed on compatible telescopes.</summary>
/// <param name="siteId">Site that owns the instrument.</param>
/// <param name="name">Name of the instrument.</param>
/// <param name="capabilities">What the instrument can do, as normalized capability names.</param>
public sealed class Instrument(int siteId, string name, IReadOnlyList<string> capabilities)
{
    /// <summary>Telescopes on which the instrument can be installed.</summary>
    private readonly List<InstrumentCompatibility> compatibilities = [];

    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Site that owns the instrument.</summary>
    public int SiteId { get; private set; } = siteId;

    /// <summary>Name of the instrument.</summary>
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.InstrumentNameInvalid, "Instrument name");

    /// <summary>What the instrument can do, as normalized capability names.</summary>
    public IReadOnlyList<string> Capabilities { get; private set; } = Common.Capabilities.Normalize(
        capabilities: capabilities,
        code: ErrorCodes.InstrumentCapabilityInvalid
    );

    /// <summary>Telescopes on which the instrument can be installed.</summary>
    public IReadOnlyList<InstrumentCompatibility> Compatibilities
    {
        get => this.compatibilities;
    }

    /// <summary>Allows the instrument on a telescope of the same site.</summary>
    /// <param name="telescope">Telescope to allow the instrument on.</param>
    /// <exception cref="DomainException">The telescope is at another site or is already allowed.</exception>
    public void AllowOn(Telescope telescope)
    {
        if(telescope.SiteId != SiteId)
        {
            throw new DomainException(ErrorCodes.InstrumentOtherSite, $"Telescope {telescope.Id} belongs to another site than instrument {Id}.");
        }
        if(IsCompatibleWith(telescope.Id))
        {
            throw new DomainException(
                code: ErrorCodes.InstrumentAlreadyCompatible,
                message: $"Instrument {Id} is already compatible with telescope {telescope.Id}.",
                kind: DomainErrorKind.Conflict
            );
        }
        this.compatibilities.Add(new InstrumentCompatibility(telescope.Id));
    }

    /// <summary>Tells whether the instrument can be installed on the telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns><c>true</c> if the instrument can be installed on the telescope; otherwise, <c>false</c>.</returns>
    public bool IsCompatibleWith(int telescopeId)
    {
        return this.compatibilities.Exists(c => c.TelescopeId == telescopeId);
    }

    /// <summary>Tells whether the instrument has all the required capabilities.</summary>
    /// <param name="requirements">Capabilities to look for.</param>
    /// <returns><c>true</c> if the instrument has all the required capabilities; otherwise, <c>false</c>.</returns>
    public bool Covers(IReadOnlyList<string> requirements)
    {
        return Common.Capabilities.Covers(Capabilities, requirements);
    }
}