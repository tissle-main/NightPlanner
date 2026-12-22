using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Internal;

internal sealed record Catalog(
    IReadOnlyList<SiteProfile> SiteProfiles,
    IReadOnlyList<Site> Sites,
    IReadOnlyList<Telescope> Telescopes,
    IReadOnlyList<Instrument> Instruments,
    IReadOnlyList<Target> Targets,
    IReadOnlySet<int> NeverVisible,
    IReadOnlySet<int> ShortVisible
);