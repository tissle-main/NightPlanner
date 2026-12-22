using FluentValidation;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal sealed class ChangeAssignmentsValidator : AbstractValidator<ChangeAssignmentsRequest>
{
    #region Static
    private const string StartMessage = "The start is out of range.";

    private static List<int> NamedBlocks(ChangeAssignmentsRequest request)
    {
        IEnumerable<int?> added = (request.Add ?? []).Select(a => a?.ObId);
        IEnumerable<int?> moved = (request.Move ?? []).Select(m => m?.ObId);
        return added.Concat(moved).OfType<int>().Concat(request.Remove ?? []).ToList();
    }
    private static bool HasValidSize(ChangeAssignmentsRequest request)
    {
        int count = (request.Add?.Count ?? 0) + (request.Move?.Count ?? 0) + (request.Remove?.Count ?? 0);
        return count is > 0 and <= ChangeAssignmentsRequest.MaxChanges;
    }
    private static bool NamesBlocksOnce(ChangeAssignmentsRequest request)
    {
        List<int> named = NamedBlocks(request);
        return named.Distinct().Count() == named.Count;
    }
    private static bool IsComplete(AddedAssignment? added)
    {
        return added is { ObId: not null, TelescopeId: not null, InstrumentId: not null, Start: not null };
    }
    private static bool IsComplete(MovedAssignment? moved)
    {
        return moved is { ObId: not null } and not { TelescopeId: null, InstrumentId: null, Start: null };
    }
    private static bool HasPossibleStart(DateTimeOffset? start)
    {
        //Leaves room for the duration: a later start would overflow the date.
        return start is null || start <= DateTimeOffset.MaxValue.AddMinutes(-ObservationBlock.MaxDurationMinutes);
    }
    #endregion

    #region Instance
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