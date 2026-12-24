namespace NightPlanner.Api.Persistence;

internal sealed class AuditEntry(string userId, AuditAction action, int programId, int observationBlockId, DateTimeOffset occurredAt)
{
    public long Id { get; private set; }
    public string UserId { get; private set; } = userId;
    public AuditAction Action { get; private set; } = action;
    public int ProgramId { get; private set; } = programId;
    public int ObservationBlockId { get; private set; } = observationBlockId;
    public DateTimeOffset OccurredAt { get; private set; } = occurredAt;
    public int? CauseBlockId { get; init; }
    public string? Details { get; init; }
}