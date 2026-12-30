namespace NightPlanner.Api.Persistence;

/// <summary>Record of a change that a user made to a block.</summary>
/// <param name="userId">User who made the change.</param>
/// <param name="action">What was done.</param>
/// <param name="programId">Program of the block.</param>
/// <param name="observationBlockId">Changed block.</param>
/// <param name="occurredAt">Moment of the change.</param>
internal sealed class AuditEntry(string userId, AuditAction action, int programId, int observationBlockId, DateTimeOffset occurredAt)
{
    /// <summary>Identifier assigned by the database.</summary>
    public long Id { get; private set; }

    /// <summary>User who made the change.</summary>
    public string UserId { get; private set; } = userId;

    /// <summary>What was done.</summary>
    public AuditAction Action { get; private set; } = action;

    /// <summary>Program of the block.</summary>
    public int ProgramId { get; private set; } = programId;

    /// <summary>Changed block.</summary>
    public int ObservationBlockId { get; private set; } = observationBlockId;

    /// <summary>Moment of the change.</summary>
    public DateTimeOffset OccurredAt { get; private set; } = occurredAt;

    /// <summary>Block whose change caused this one; null when the block was changed directly.</summary>
    public int? CauseBlockId { get; init; }

    /// <summary>Additional data in JSON; null when there is none.</summary>
    public string? Details { get; init; }
}