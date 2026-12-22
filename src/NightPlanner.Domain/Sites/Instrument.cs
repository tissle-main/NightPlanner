using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

public sealed class Instrument(int siteId, string name, IReadOnlyList<string> capabilities)
{
    private readonly List<InstrumentCompatibility> compatibilities = [];

    public int Id { get; internal init; }
    public int SiteId { get; private set; } = siteId;
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.InstrumentNameInvalid, "Instrument name");
    public IReadOnlyList<string> Capabilities { get; private set; } = Common.Capabilities.Normalize(
        capabilities: capabilities,
        code: ErrorCodes.InstrumentCapabilityInvalid
    );
    public IReadOnlyList<InstrumentCompatibility> Compatibilities
    {
        get => this.compatibilities;
    }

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
    public bool IsCompatibleWith(int telescopeId)
    {
        return this.compatibilities.Exists(c => c.TelescopeId == telescopeId);
    }
    public bool Covers(IReadOnlyList<string> requirements)
    {
        return Common.Capabilities.Covers(Capabilities, requirements);
    }
}