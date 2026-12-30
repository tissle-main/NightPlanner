using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

/// <summary>Place in a plan for which a block is generated later.</summary>
/// <param name="Context">Night of the slot.</param>
/// <param name="TelescopeId">Telescope of the slot.</param>
/// <param name="Instrument">Instrument of the slot.</param>
/// <param name="TargetId">Target observed in the slot.</param>
/// <param name="Start">Start of the slot, UTC.</param>
/// <param name="End">End of the slot, UTC, exclusive.</param>
/// <param name="MaxCloudCover">Cloud cover limit that the forecast meets, in percent.</param>
/// <param name="MaxSeeing">Seeing limit that the forecast meets, in arcseconds.</param>
internal sealed record Slot(
    NightContext Context,
    int TelescopeId,
    Instrument Instrument,
    int TargetId,
    DateTimeOffset Start,
    DateTimeOffset End,
    decimal MaxCloudCover,
    decimal MaxSeeing
);