namespace NightPlanner.Domain.Plans;

public enum PlanVersionCause
{
    Publication,
    ManualChange,
    Opportunity,
    Weather,
    Withdrawal,
    Rollback,
    Failure,
    SeriesExpiry,
}