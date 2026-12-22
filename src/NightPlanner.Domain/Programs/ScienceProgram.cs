using System.Globalization;
using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Programs;

public sealed class ScienceProgram(string name, ProgramCategory category, string principalInvestigatorId, int allocatedMinutes)
{
    #region Static
    private static void RequirePositive(int minutes)
    {
        Guard.Positive(minutes, ErrorCodes.QuotaMinutesInvalid, "Minutes");
    }
    #endregion

    #region Instance
    public int Id { get; internal init; }
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.ProgramNameInvalid, "Program name");
    public ProgramCategory Category { get; private set; } = Guard.Defined(category, ErrorCodes.ProgramCategoryInvalid, "Program category");
    public string PrincipalInvestigatorId { get; private set; } = Guard.Text(
        value: principalInvestigatorId,
        maxLength: Limits.IdentifierMaxLength,
        code: ErrorCodes.ProgramPiInvalid,
        name: "Principal investigator"
    );
    public int AllocatedMinutes { get; private set; } = Guard.AtLeast(allocatedMinutes, 0, ErrorCodes.ProgramAllocationInvalid, "Allocated minutes");
    public int UsedMinutes { get; private set; }
    public int ReservedMinutes { get; private set; }
    public int RemainingMinutes
    {
        get => AllocatedMinutes - UsedMinutes - ReservedMinutes;
    }

    private void RequireReserved(int minutes)
    {
        if(minutes > ReservedMinutes)
        {
            throw new DomainException(
                code: ErrorCodes.QuotaNotReserved,
                message: string.Create(CultureInfo.InvariantCulture, $"Program {Id} has {ReservedMinutes} reserved minutes, {minutes} requested."),
                kind: DomainErrorKind.Conflict
            );
        }
    }
    public void Reserve(int minutes)
    {
        RequirePositive(minutes);
        if(minutes > RemainingMinutes)
        {
            throw new DomainException(
                code: ErrorCodes.QuotaExceeded,
                message: string.Create(CultureInfo.InvariantCulture, $"Program {Id} has {RemainingMinutes} minutes left, {minutes} requested."),
                kind: DomainErrorKind.Conflict
            );
        }
        ReservedMinutes += minutes;
    }
    public void Release(int minutes)
    {
        RequirePositive(minutes);
        RequireReserved(minutes);
        ReservedMinutes -= minutes;
    }
    public void Consume(int minutes)
    {
        RequirePositive(minutes);
        RequireReserved(minutes);
        ReservedMinutes -= minutes;
        UsedMinutes += minutes;
    }
    #endregion
}