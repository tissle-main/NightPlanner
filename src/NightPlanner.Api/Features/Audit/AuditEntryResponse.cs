namespace NightPlanner.Api.Features.Audit;

/// <summary>Entry of the audit log.</summary>
/// <param name="Id">Identifier of the entry.</param>
/// <param name="OccurredAt">Moment of the action.</param>
/// <param name="UserId">User who made the change.</param>
/// <param name="Action">What was done.</param>
/// <param name="ProgramId">Program of the block.</param>
/// <param name="ObId">Changed observation block.</param>
/// <param name="CauseObId">Block whose change caused this one; null when the block was changed directly.</param>
/// <param name="Dependencies">Dependencies before and after; null for other actions.</param>
internal sealed record AuditEntryResponse(
    long Id,
    DateTimeOffset OccurredAt,
    string UserId,
    string Action,
    int ProgramId,
    int ObId,
    int? CauseObId,
    DependencyChange? Dependencies
);