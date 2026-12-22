using NightPlanner.Domain.Sites;

namespace NightPlanner.DataGen.Internal;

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