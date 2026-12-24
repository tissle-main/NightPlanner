namespace NightPlanner.Api.Persistence;

internal enum AuditAction
{
    Submission,
    DependencyChange,
    Withdrawal,
    Cancellation,
}