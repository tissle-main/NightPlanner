namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Identifiers that imported records may refer to.</summary>
/// <param name="BlockIds">Existing blocks.</param>
/// <param name="TelescopeIds">Existing telescopes.</param>
/// <param name="InstrumentIds">Existing instruments.</param>
public sealed record ImportReferences(IReadOnlySet<int> BlockIds, IReadOnlySet<int> TelescopeIds, IReadOnlySet<int> InstrumentIds);