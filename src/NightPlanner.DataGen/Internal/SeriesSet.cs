using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.DataGen.Internal;

internal sealed record SeriesSet(IReadOnlyList<CadenceSeries> Series, IReadOnlyList<ObservationBlock> Instances);