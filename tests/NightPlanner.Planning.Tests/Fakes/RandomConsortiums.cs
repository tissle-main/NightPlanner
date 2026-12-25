using CsCheck;
using NightPlanner.Planning.Consortium;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class RandomConsortiums
{
    private const int Sites = 3;
    private const int IdsPerSite = 10;

    public static Gen<IReadOnlyList<SiteSnapshot>> Snapshots { get; } = RandomNights.Snapshots.Array[Sites].Select(nights =>
    {
        //Every site has its own telescopes, weather and visibility, but the blocks and the quotas are common.
        IEnumerable<SiteSnapshot> sites = nights.Index().Select(
            n => new SiteSnapshot(n.Index + 1, ToSite(n.Item, nights[0], n.Index * IdsPerSite))
        );
        return (IReadOnlyList<SiteSnapshot>)sites.ToList();
    });

    private static PlanningSnapshot ToSite(PlanningSnapshot night, PlanningSnapshot common, int offset)
    {
        return night with
        {
            Telescopes = night.Telescopes.Select(ToOwn).ToList(),
            Now = common.Now,
            Targets = common.Targets,
            Programs = common.Programs,
            Blocks = common.Blocks,
        };

        PlanningTelescope ToOwn(PlanningTelescope telescope)
        {
            return telescope with
            {
                Id = telescope.Id + offset,
                InstalledInstruments = telescope.InstalledInstruments.Select(i => i with { Id = i.Id + offset }).ToList(),
            };
        }
    }
}