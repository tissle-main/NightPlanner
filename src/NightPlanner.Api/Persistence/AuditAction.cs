namespace NightPlanner.Api.Persistence;

/// <summary>Action recorded in the audit log.</summary>
internal enum AuditAction
{
    /// <summary>A block was submitted.</summary>
    Submission,

    /// <summary>The dependencies of a block were replaced.</summary>
    DependencyChange,

    /// <summary>A block was withdrawn.</summary>
    Withdrawal,

    /// <summary>A block was cancelled because of another one.</summary>
    Cancellation,
}