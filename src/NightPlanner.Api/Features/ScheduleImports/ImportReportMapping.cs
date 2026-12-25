using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports;

internal static class ImportReportMapping
{
    private static ImportedAssignmentResponse ToAssignment(ImportedAssignment assignment)
    {
        return new ImportedAssignmentResponse(
            Index: assignment.Index,
            ObId: assignment.BlockId,
            TelescopeId: assignment.TelescopeId,
            InstrumentId: assignment.InstrumentId,
            Start: assignment.Start,
            End: assignment.End
        );
    }
    private static ExcerptResponse<TResponse> Map<T, TResponse>(Excerpt<T> excerpt, Func<T, TResponse> map)
    {
        return new ExcerptResponse<TResponse>(excerpt.Total, excerpt.Items.Select(map).ToList());
    }
    private static OverlapResponse ToResponse(Overlap overlap)
    {
        return new OverlapResponse(ToAssignment(overlap.First), ToAssignment(overlap.Second));
    }
    private static ArchiveConflictResponse ToResponse(ArchiveConflict conflict)
    {
        return new ArchiveConflictResponse(
            Record: ToAssignment(conflict.Imported),
            Archived: new ArchivedAssignmentResponse(
                ObId: conflict.Archived.ObservationBlockId,
                TelescopeId: conflict.Archived.TelescopeId,
                InstrumentId: conflict.Archived.InstrumentId,
                Start: conflict.Archived.Start,
                End: conflict.Archived.End
            )
        );
    }

    public static ImportReportResponse ToResponse(this ImportReport report, TimeSpan elapsed)
    {
        return new ImportReportResponse(
            RecordCount: report.RecordCount,
            ValidCount: report.ValidCount,
            TelescopeOverlaps: Map(report.TelescopeOverlaps, ToResponse),
            InstrumentOverlaps: Map(report.InstrumentOverlaps, ToResponse),
            Duplicates: Map(report.Duplicates, d => new DuplicateResponse(d.BlockId, d.RecordCount, d.Records)),
            InvalidRecords: Map(report.InvalidRecords, r => new InvalidRecordResponse(r.Index, r.BlockId, r.Errors)),
            ElapsedMs: (long)elapsed.TotalMilliseconds
        );
    }
    public static ScheduleImportResult ToResult(this ArchiveImportResult result, string policy, TimeSpan elapsed)
    {
        return new ScheduleImportResult(
            Policy: policy,
            IsRejected: result.IsRejected,
            SavedCount: result.Kept.Count,
            AlreadyArchivedCount: result.AlreadyArchivedCount,
            DiscardedCount: result.Report.ValidCount - result.AlreadyArchivedCount - result.Kept.Count,
            ArchiveConflicts: Map(result.ArchiveConflicts, ToResponse),
            Report: result.Report.ToResponse(elapsed)
        );
    }
}