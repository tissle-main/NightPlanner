using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.DataGen.Internal;

/// <summary>Generated series.</summary>
/// <param name="Series">Series.</param>
/// <param name="Instances">Instances of all the series.</param>
internal sealed record SeriesSet(IReadOnlyList<CadenceSeries> Series, IReadOnlyList<ObservationBlock> Instances);