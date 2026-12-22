using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal static class ImportReportMapping
{
    private static ExcerptResponse<TResponse> Map<T, TResponse>(Excerpt<T> excerpt, Func<T, TResponse> map)
    {
        return new ExcerptResponse<TResponse>(excerpt.Total, excerpt.Items.Select(map).ToList());
    }
    private static OverlapResponse ToResponse(Overlap overlap)
    {
        return new OverlapResponse(ToAssignment(overlap.First), ToAssignment(overlap.Second));

        static ImportedAssignmentResponse ToAssignment(ImportedAssignment assignment)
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
    }

    public static ImportReportResponse ToResponse(this ImportReport report, TimeSpan elapsed)
    {
        return new ImportReportResponse(
            RecordCount: report.RecordCount,
            ValidCount: report.ValidCount,
            TelescopeOverlaps: Map(report.TelescopeOverlaps, ToResponse),
            InstrumentOverlaps: Map(report.InstrumentOverlaps, ToResponse),
            Duplicates: Map(report.Duplicates, d => new DuplicateResponse(d.BlockId, d.Records)),
            InvalidRecords: Map(report.InvalidRecords, r => new InvalidRecordResponse(r.Index, r.BlockId, r.Errors)),
            ElapsedMs: (long)elapsed.TotalMilliseconds
        );
    }
}