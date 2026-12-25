using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record ImportedRecord(long? ObId, long? TelescopeId, long? InstrumentId, DateTimeOffset? Start, DateTimeOffset? End)
{
    #region Static
    public static ImportRecord ToRecord(ImportedRecord? item, int index)
    {
        return new ImportRecord(index, item?.ObId, item?.TelescopeId, item?.InstrumentId, item?.Start, item?.End);
    }
    #endregion
}