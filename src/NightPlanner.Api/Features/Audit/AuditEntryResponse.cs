namespace NightPlanner.Api.Features.Audit;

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