namespace NightPlanner.Planning.ScheduleImports;

public sealed record ImportReferences(IReadOnlySet<int> BlockIds, IReadOnlySet<int> TelescopeIds, IReadOnlySet<int> InstrumentIds);