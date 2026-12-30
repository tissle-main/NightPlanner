namespace NightPlanner.Api.Features.Audit;

/// <summary>Error codes of the audit endpoint.</summary>
internal static class AuditCodes
{
    /// <summary>The period does not end after it starts.</summary>
    public const string PeriodInvalid = "audit_period_invalid";
}