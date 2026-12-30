using System.Globalization;
using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Programs;

/// <summary>Science program with a quota of telescope time.</summary>
/// <param name="name">Name of the program.</param>
/// <param name="category">Scientific priority of the program.</param>
/// <param name="principalInvestigatorId">User who leads the program and owns its blocks.</param>
/// <param name="allocatedMinutes">Total quota, in minutes.</param>
/// <remarks>Used and reserved minutes together never exceed the allocated ones.</remarks>
public sealed class ScienceProgram(string name, ProgramCategory category, string principalInvestigatorId, int allocatedMinutes)
{
    #region Static
    /// <summary>Requires a positive number of minutes.</summary>
    /// <param name="minutes">Number of minutes to check.</param>
    /// <exception cref="DomainException">The number of minutes is not positive.</exception>
    private static void RequirePositive(int minutes)
    {
        Guard.Positive(minutes, ErrorCodes.QuotaMinutesInvalid, "Minutes");
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Name of the program.</summary>
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.ProgramNameInvalid, "Program name");

    /// <summary>Scientific priority of the program.</summary>
    public ProgramCategory Category { get; private set; } = Guard.Defined(category, ErrorCodes.ProgramCategoryInvalid, "Program category");

    /// <summary>User who leads the program and owns its blocks.</summary>
    public string PrincipalInvestigatorId { get; private set; } = Guard.Text(
        value: principalInvestigatorId,
        maxLength: Limits.IdentifierMaxLength,
        code: ErrorCodes.ProgramPiInvalid,
        name: "Principal investigator"
    );

    /// <summary>Total quota, in minutes.</summary>
    public int AllocatedMinutes { get; private set; } = Guard.AtLeast(allocatedMinutes, 0, ErrorCodes.ProgramAllocationInvalid, "Allocated minutes");

    /// <summary>Minutes of completed observations.</summary>
    public int UsedMinutes { get; private set; }

    /// <summary>Minutes of blocks that are scheduled or being observed.</summary>
    public int ReservedMinutes { get; private set; }

    /// <summary>Minutes that can still be reserved.</summary>
    public int RemainingMinutes
    {
        get => AllocatedMinutes - UsedMinutes - ReservedMinutes;
    }

    /// <summary>Throws when fewer minutes are reserved than requested.</summary>
    /// <param name="minutes">Number of minutes that have to be reserved.</param>
    /// <exception cref="DomainException">Fewer minutes are reserved.</exception>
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

    /// <summary>Reserves minutes for a scheduled block.</summary>
    /// <param name="minutes">Number of minutes.</param>
    /// <exception cref="DomainException">The number is not positive or is larger than the remaining quota.</exception>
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

    /// <summary>Returns reserved minutes to the quota.</summary>
    /// <param name="minutes">Number of minutes.</param>
    /// <exception cref="DomainException">The number is not positive or is larger than the reserved time.</exception>
    public void Release(int minutes)
    {
        RequirePositive(minutes);
        RequireReserved(minutes);
        ReservedMinutes -= minutes;
    }

    /// <summary>Turns reserved minutes into used ones.</summary>
    /// <param name="minutes">Number of minutes.</param>
    /// <exception cref="DomainException">The number is not positive or is larger than the reserved time.</exception>
    public void Consume(int minutes)
    {
        RequirePositive(minutes);
        RequireReserved(minutes);
        ReservedMinutes -= minutes;
        UsedMinutes += minutes;
    }
    #endregion
}