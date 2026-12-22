namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record ImportedRecord(long? ObId, long? TelescopeId, long? InstrumentId, DateTimeOffset? Start, DateTimeOffset? End);