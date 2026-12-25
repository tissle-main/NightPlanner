namespace NightPlanner.Domain.Plans;

public enum PlanVersionCause
{
    Publication,
    ManualChange,
    Opportunity,
    Weather,
    Maintenance,
    Withdrawal,
    Rollback,
    Failure,
    SeriesExpiry,
}