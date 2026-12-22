using NightPlanner.Domain.Common;

namespace NightPlanner.Planning.ScheduleImports;

public static class ScheduleImportChecker
{
    private static List<string> ErrorsOf(ImportRecord record, ImportReferences known)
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
    private static Excerpt<DuplicateBlock> FindDuplicates(List<ImportedAssignment> assignments, int limit)
    {
        List<IGrouping<int, ImportedAssignment>> repeated = assignments.GroupBy(a => a.BlockId).Where(g => g.Skip(1).Any()).ToList();
        IEnumerable<DuplicateBlock> first = repeated.OrderBy(g => g.Key).Take(limit).Select(
            g => new DuplicateBlock(g.Key, g.Select(a => a.Index).Order().ToList())
        );
        return new Excerpt<DuplicateBlock>(repeated.Count, first.ToList());
    }
    public static ImportReport Check(IReadOnlyList<ImportRecord> records, ImportReferences known, int limit)
    {
        List<ImportedAssignment> valid = new(records.Count);
        List<InvalidRecord> invalid = [];
        foreach(ImportRecord record in records)
        {
            List<string> errors = ErrorsOf(record, known);
            if(errors.Count > 0)
            {
                invalid.Add(new InvalidRecord(record.Index, record.BlockId, errors));
                continue;
            }
            valid.Add(new ImportedAssignment(
                Index: record.Index,
                BlockId: (int)record.BlockId.GetValueOrDefault(),
                TelescopeId: (int)record.TelescopeId.GetValueOrDefault(),
                InstrumentId: (int)record.InstrumentId.GetValueOrDefault(),
                Start: record.Start.GetValueOrDefault(),
                End: record.End.GetValueOrDefault()
            ));
        }
        return new ImportReport(
            RecordCount: records.Count,
            ValidCount: valid.Count,
            TelescopeOverlaps: OverlapSearch.OnTelescopes(valid, limit),
            InstrumentOverlaps: OverlapSearch.OfInstruments(valid, limit),
            Duplicates: FindDuplicates(valid, limit),
            InvalidRecords: new Excerpt<InvalidRecord>(invalid.Count, invalid.OrderBy(r => r.Index).Take(limit).ToList())
        );
    }
}