using NightPlanner.Domain.Common;

namespace NightPlanner.Planning.ScheduleImports;

internal static class ImportRecordCheck
{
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