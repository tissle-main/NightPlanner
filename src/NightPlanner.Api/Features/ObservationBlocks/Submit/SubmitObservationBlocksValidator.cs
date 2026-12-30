using FluentValidation;
using FluentValidation.Results;
using NightPlanner.Api.Infrastructure.Errors;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Validates a batch of blocks.</summary>
internal sealed class SubmitObservationBlocksValidator : AbstractValidator<SubmitObservationBlocksRequest>
{
    #region Static
    /// <summary>Largest number of blocks in a batch.</summary>
    public const int MaxBatchSize = 500;

    /// <summary>Checks that client keys are unique and that dependencies refer to known ones.</summary>
    /// <param name="items">Blocks of the batch; null when the list is missing.</param>
    /// <param name="context">Request being validated, to which the errors are added.</param>
    private static void CheckClientKeys(
        IReadOnlyList<NewObservationBlock>? items,
        ValidationContext<SubmitObservationBlocksRequest> context
    )
    {
        if(items is null)
        {
            return;
        }
        HashSet<string> keys = new(StringComparer.Ordinal);
        for(int i = 0; i < items.Count; i++)
        {
            string? key = items[i]?.ClientKey;
            if(IsRepeated(key))
            {
                Fail(Path(i, "ClientKey"), ObservationBlockCodes.ClientKeyDuplicate, $"Client key '{key}' is used more than once.");
            }
        }
        for(int i = 0; i < items.Count; i++)
        {
            IReadOnlyList<NewDependency> dependencies = items[i]?.Dependencies ?? [];
            for(int j = 0; j < dependencies.Count; j++)
            {
                string? key = dependencies[j]?.ClientKey;
                if(IsUnknown(key))
                {
                    Fail(
                        path: Path(i, FormattableString.Invariant($"Dependencies[{j}].ClientKey")),
                        code: ObservationBlockCodes.ClientKeyUnknown,
                        message: $"There is no block with client key '{key}' in the request."
                    );
                }
            }
        }

        bool IsRepeated(string? key)
        {
            return key is not null && !keys.Add(key);
        }

        bool IsUnknown(string? key)
        {
            return key is not null && !keys.Contains(key);
        }

        static string Path(int index, string property)
        {
            return FormattableString.Invariant($"ObservationBlocks[{index}].{property}");
        }

        void Fail(string path, string code, string message)
        {
            ValidationFailure failure = new(path, message)
            {
                ErrorCode = code,
            };
            context.AddFailure(failure);
        }
    }
    #endregion

    #region Instance
    /// <summary>Defines the validation rules.</summary>
    public SubmitObservationBlocksValidator()
    {
        IRuleBuilderInitial<SubmitObservationBlocksRequest, IReadOnlyList<NewObservationBlock>?> batch = RuleFor(r => r.ObservationBlocks);
        batch.Cascade(CascadeMode.Stop);
        IRuleBuilderOptions<SubmitObservationBlocksRequest, IReadOnlyList<NewObservationBlock>?> presenceRule = batch.NotNull();
        presenceRule.WithErrorCode(RequestErrors.FieldRequiredCode);
        IRuleBuilderOptions<SubmitObservationBlocksRequest, IReadOnlyList<NewObservationBlock>?> sizeRule = presenceRule.Must(items =>
        {
            return items!.Count is > 0 and <= MaxBatchSize;
        });
        sizeRule.WithErrorCode(ObservationBlockCodes.BatchSizeInvalid);
        sizeRule.WithMessage(FormattableString.Invariant($"A request must contain from 1 to {MaxBatchSize} observation blocks."));
        When(r => r.ObservationBlocks is { Count: <= MaxBatchSize }, void() =>
        {
            IRuleBuilderOptions<SubmitObservationBlocksRequest, NewObservationBlock> itemRule = RuleForEach(r => r.ObservationBlocks).NotNull();
            itemRule.WithErrorCode(RequestErrors.FieldRequiredCode);
            itemRule.SetValidator(new NewObservationBlockValidator());
            RuleFor(r => r.ObservationBlocks).Custom(CheckClientKeys);
        });
    }
    #endregion
}