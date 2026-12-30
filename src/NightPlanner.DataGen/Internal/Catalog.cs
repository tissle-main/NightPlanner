using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.DataGen.Internal;

/// <summary>Data that does not depend on nights.</summary>
/// <param name="SiteProfiles">Profiles the sites were made from, in the same order.</param>
/// <param name="Sites">Sites.</param>
/// <param name="Telescopes">Telescopes of all the sites.</param>
/// <param name="Instruments">Instruments of all the sites.</param>
/// <param name="Targets">Targets.</param>
/// <param name="NeverVisible">Targets that are never visible.</param>
/// <param name="ShortVisible">Targets that are visible only for a short time.</param>
internal sealed record Catalog(
    IReadOnlyList<SiteProfile> SiteProfiles,
    IReadOnlyList<Site> Sites,
    IReadOnlyList<Telescope> Telescopes,
    IReadOnlyList<Instrument> Instruments,
    IReadOnlyList<Target> Targets,
    IReadOnlySet<int> NeverVisible,
    IReadOnlySet<int> ShortVisible
);