using NightPlanner.Domain.Common;

namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Checks single records of an import.</summary>
internal static class ImportRecordCheck
{
    /// <summary>Returns the codes of all the errors in the record; empty when it is valid.</summary>
    /// <param name="record">Record to check.</param>
    /// <param name="known">Identifiers that records may refer to.</param>
    /// <param name="now">Current time; observations must have ended by it. Null when the time is not checked.</param>
    /// <returns>The codes of all the errors in the record; empty when it is valid.</returns>
    public static List<string> FindErrors(ImportRecord record, ImportReferences known, DateTimeOffset? now)
    {
        List<string> errors = [];
        if(IsIncomplete(record))
        {
            errors.Add(ImportErrorCodes.FieldMissing);
        }
        if(IsUnknown(record.BlockId, known.BlockIds))
        {
            errors.Add(ImportErrorCodes.BlockUnknown);
        }
        if(IsUnknown(record.TelescopeId, known.TelescopeIds))
        {
            errors.Add(ImportErrorCodes.TelescopeUnknown);
        }
        if(IsUnknown(record.InstrumentId, known.InstrumentIds))
        {
            errors.Add(ImportErrorCodes.InstrumentUnknown);
        }
        if(FindTimeError(record) is string timeError)
        {
            errors.Add(timeError);
        }
        if(record.End > now)
        {
            errors.Add(ImportErrorCodes.NotInPast);
        }
        return errors;

        static bool IsIncomplete(ImportRecord record)
        {
            return record is { BlockId: null } or { TelescopeId: null } or { InstrumentId: null } or { Start: null } or { End: null };
        }

        static bool IsUnknown(long? id, IReadOnlySet<int> knownIds)
        {
            return id is long value && (value is < int.MinValue or > int.MaxValue || !knownIds.Contains((int)value));
        }

        static string? FindTimeError(ImportRecord record)
        {
            if(record is { Start: DateTimeOffset start, End: DateTimeOffset end })
            {
                return TimeInterval.FindError(start, end);
            }
            return null;
        }
    }
}