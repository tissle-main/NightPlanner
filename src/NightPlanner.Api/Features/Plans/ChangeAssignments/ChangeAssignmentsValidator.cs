using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

/// <summary>Validates a request for manual changes.</summary>
internal sealed class ChangeAssignmentsValidator : AbstractValidator<ChangeAssignmentsRequest>
{
    #region Static
    /// <summary>Message about a start that is out of range.</summary>
    private const string StartMessage = "The start is out of range.";

    /// <summary>Returns all the blocks named in the request, with repetitions.</summary>
    /// <param name="request">Request to validate.</param>
    /// <returns>All the blocks named in the request, with repetitions.</returns>
    private static List<int> NamedBlocks(ChangeAssignmentsRequest request)
    {
        IEnumerable<int?> added = (request.Add ?? []).Select(a => a?.ObId);
        IEnumerable<int?> moved = (request.Move ?? []).Select(m => m?.ObId);
        return added.Concat(moved).OfType<int>().Concat(request.Remove ?? []).ToList();
    }

    /// <summary>Tells whether the number of changes is within the limits.</summary>
    /// <param name="request">Request to validate.</param>
    /// <returns><c>true</c> if the number of changes is within the limits; otherwise, <c>false</c>.</returns>
    private static bool HasValidSize(ChangeAssignmentsRequest request)
    {
        int count = (request.Add?.Count ?? 0) + (request.Move?.Count ?? 0) + (request.Remove?.Count ?? 0);
        return count is > 0 and <= ChangeAssignmentsRequest.MaxChanges;
    }

    /// <summary>Tells whether every block is named only once.</summary>
    /// <param name="request">Request to validate.</param>
    /// <returns><c>true</c> if every block is named only once; otherwise, <c>false</c>.</returns>
    private static bool NamesBlocksOnce(ChangeAssignmentsRequest request)
    {
        List<int> named = NamedBlocks(request);
        return named.Distinct().Count() == named.Count;
    }

    /// <summary>Tells whether an added assignment has all the fields.</summary>
    /// <param name="added">Assignment to check.</param>
    /// <returns><c>true</c> if an added assignment has all the fields; otherwise, <c>false</c>.</returns>
    private static bool IsComplete(AddedAssignment? added)
    {
        return added is { ObId: not null, TelescopeId: not null, InstrumentId: not null, Start: not null };
    }

    /// <summary>Tells whether a moved assignment names a block and at least one new value.</summary>
    /// <param name="moved">Assignment to check.</param>
    /// <returns><c>true</c> if a moved assignment names a block and at least one new value; otherwise, <c>false</c>.</returns>
    private static bool IsComplete(MovedAssignment? moved)
    {
        return moved is { ObId: not null } and not { TelescopeId: null, InstrumentId: null, Start: null };
    }

    /// <summary>Tells whether the end of the observation can still be represented.</summary>
    /// <param name="start">Start to check; null when it is not given.</param>
    /// <returns><c>true</c> if the end of the observation can still be represented; otherwise, <c>false</c>.</returns>
    private static bool HasPossibleStart(DateTimeOffset? start)
    {
        //Leaves room for the duration: a later start would overflow the date.
        return start is null || start <= DateTimeOffset.MaxValue.AddMinutes(-ObservationBlock.MaxDurationMinutes);
    }
    #endregion

    #region Instance
    /// <summary>Defines the validation rules.</summary>
    public ChangeAssignmentsValidator()
    {
        IRuleBuilderOptions<ChangeAssignmentsRequest, ChangeAssignmentsRequest> size = RuleFor(r => r).Must(HasValidSize);
        size.OverridePropertyName(string.Empty).WithErrorCode(PlanCodes.ChangesSizeInvalid);
        size.WithMessage(FormattableString.Invariant($"A request must have from 1 to {ChangeAssignmentsRequest.MaxChanges} changes."));

        IRuleBuilderOptions<ChangeAssignmentsRequest, ChangeAssignmentsRequest> once = RuleFor(r => r).Must(NamesBlocksOnce);
        once.OverridePropertyName(string.Empty).WithErrorCode(PlanCodes.ChangesObDuplicate);
        once.WithMessage("An observation block can be changed only once in a request.");

        IRuleBuilderOptions<ChangeAssignmentsRequest, AddedAssignment> added = RuleForEach(r => r.Add).Must(a => IsComplete(a));
        added.WithErrorCode(RequestErrors.FieldRequiredCode);
        added.WithMessage("An added assignment must have obId, telescopeId, instrumentId and start.");

        IRuleBuilderOptions<ChangeAssignmentsRequest, MovedAssignment> moved = RuleForEach(r => r.Move).Must(m => IsComplete(m));
        moved.WithErrorCode(RequestErrors.FieldRequiredCode);
        moved.WithMessage("A moved assignment must have obId and at least one of telescopeId, instrumentId and start.");

        RuleForEach(r => r.Add).Must(a => HasPossibleStart(a?.Start)).WithErrorCode(PlanCodes.StartInvalid).WithMessage(StartMessage);
        RuleForEach(r => r.Move).Must(m => HasPossibleStart(m?.Start)).WithErrorCode(PlanCodes.StartInvalid).WithMessage(StartMessage);
    }
    #endregion
}