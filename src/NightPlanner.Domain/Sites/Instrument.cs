using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

public sealed class Instrument(int siteId, string name, IReadOnlyList<string> capabilities)
{
    private readonly List<InstrumentCompatibility> compatibilities = [];

    public int Id { get; private set; }
    public int SiteId { get; private set; } = siteId;
    public string Name { get; private set; } = Guard.NotBlank(name, "instrument_name_required", "Instrument name");
    public IReadOnlyList<string> Capabilities { get; private set; } = Common.Capabilities.Normalize(capabilities, "instrument_capability_required");
    public IReadOnlyList<InstrumentCompatibility> Compatibilities
    {
        get => this.compatibilities;
    }

    public void AllowOn(Telescope telescope)
    {
        if(telescope.SiteId != SiteId)
        {
            throw new DomainException("instrument_other_site", $"Telescope {telescope.Id} belongs to another site than instrument {Id}.");
        }
        if(IsCompatibleWith(telescope.Id))
        {
            throw new DomainException("instrument_already_compatible", $"Instrument {Id} is already compatible with telescope {telescope.Id}.");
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