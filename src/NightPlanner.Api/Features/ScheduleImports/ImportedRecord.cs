using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Record of an imported file as it is written in JSON.</summary>
/// <param name="ObId">Observed block.</param>
/// <param name="TelescopeId">Telescope that made the observation.</param>
/// <param name="InstrumentId">Instrument that made the observation.</param>
/// <param name="Start">Start of the observation.</param>
/// <param name="End">End of the observation, exclusive.</param>
internal sealed record ImportedRecord(long? ObId, long? TelescopeId, long? InstrumentId, DateTimeOffset? Start, DateTimeOffset? End)
{
    #region Static
    /// <summary>Converts the item to a record with its position; a null item becomes an empty record.</summary>
    /// <param name="item">Item of the file; null when the file has null in its place.</param>
    /// <param name="index">Zero-based position in the file.</param>
    /// <returns>The record with its position.</returns>
    public static ImportRecord ToRecord(ImportedRecord? item, int index)
    {
        return new ImportRecord(index, item?.ObId, item?.TelescopeId, item?.InstrumentId, item?.Start, item?.End);
    }
    #endregion
}