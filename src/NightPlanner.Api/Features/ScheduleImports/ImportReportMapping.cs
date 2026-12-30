using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Converts import reports to responses.</summary>
internal static class ImportReportMapping
{
    /// <summary>Converts an imported assignment.</summary>
    /// <param name="assignment">Assignment to convert.</param>
    /// <returns>The converted response.</returns>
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

    /// <summary>Converts the items of an excerpt.</summary>
    /// <typeparam name="T">Type of the items to convert.</typeparam>
    /// <typeparam name="TResponse">Type of the converted items.</typeparam>
    /// <param name="excerpt">Excerpt to convert.</param>
    /// <param name="map">Converts one item.</param>
    /// <returns>The converted excerpt.</returns>
    private static ExcerptResponse<TResponse> Map<T, TResponse>(Excerpt<T> excerpt, Func<T, TResponse> map)
    {
        return new ExcerptResponse<TResponse>(excerpt.Total, excerpt.Items.Select(map).ToList());
    }

    /// <summary>Converts an overlap.</summary>
    /// <param name="overlap">Overlap to convert.</param>
    /// <returns>The converted response.</returns>
    private static OverlapResponse ToResponse(Overlap overlap)
    {
        return new OverlapResponse(ToAssignment(overlap.First), ToAssignment(overlap.Second));
    }

    /// <summary>Converts a conflict with the archive.</summary>
    /// <param name="conflict">Conflict to convert.</param>
    /// <returns>The converted response.</returns>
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

    /// <summary>Converts a report on a file.</summary>
    /// <param name="report">Report to convert.</param>
    /// <param name="elapsed">Time of the check.</param>
    /// <returns>The converted response.</returns>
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

    /// <summary>Converts the decision about an import to the result of the job.</summary>
    /// <param name="result">Decision about the import.</param>
    /// <param name="policy">Name of the policy for conflicts.</param>
    /// <param name="elapsed">Time of the check.</param>
    /// <returns>The result of the job.</returns>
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