using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Tests.Shared;

namespace NightPlanner.Domain.Tests.ObservationBlocks;

internal static class ObservationBlockFactory
{
    public const int DurationMinutes = 60;

    public static readonly DateTimeOffset SubmittedAt = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset NightTime = new(2026, 3, 14, 23, 0, 0, TimeSpan.Zero);

    public static ScienceProgram CreateProgram()
    {
        return new ScienceProgram("Supernova follow-up", ProgramCategory.B, "pi-1", allocatedMinutes: 600);
    }
    public static ObservationBlock Create()
    {
        return new ObservationBlock(
            programId: 0,
            targetId: 1,
            durationMinutes: DurationMinutes,
            requiredCapabilities: [KnownCapabilities.Spectroscopy, KnownCapabilities.Slit1Arcsec],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: SubmittedAt
        );
    }

    /// <summary>Creates a block and drives it through the lifecycle to the given status.</summary>
    /// <remarks>Uses the real transitions, so the program quota matches the status.</remarks>
    public static ObservationBlock CreateInStatus(ObservationBlockStatus status, ScienceProgram program)
    {
        ObservationBlock block = Create();
        switch(status)
        {
            case ObservationBlockStatus.Pending:
                break;
            case ObservationBlockStatus.Scheduled:
                block.Schedule(program);
                break;
            case ObservationBlockStatus.InProgress:
                block.Schedule(program);
                block.Start(NightTime);
                break;
            case ObservationBlockStatus.Completed:
                block.Schedule(program);
                block.Start(NightTime);
                block.Complete(program, NightTime.AddMinutes(DurationMinutes));
                break;
            case ObservationBlockStatus.Withdrawn:
                block.Withdraw(program);
                break;
            case ObservationBlockStatus.Cancelled:
                block.Cancel(program);
                break;
            case ObservationBlockStatus.Abandoned:
                for(int attempt = 0; attempt < ObservationBlock.MaxFailedAttempts; attempt++)
                {
                    block.Schedule(program);
                    block.Start(NightTime);
                    block.Fail(program);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "The status is not reachable in unit tests.");
        }
        return block;
    }
    public static void Apply(ObservationBlock block, LifecycleAction action, ScienceProgram program)
    {
        switch(action)
        {
            case LifecycleAction.Schedule:
                block.Schedule(program);
                break;
            case LifecycleAction.ReturnToPending:
                block.ReturnToPending(program, ReturnReason.Weather);
                break;
            case LifecycleAction.Start:
                block.Start(NightTime);
                break;
            case LifecycleAction.Complete:
                block.Complete(program, NightTime.AddMinutes(DurationMinutes));
                break;
            case LifecycleAction.Fail:
                block.Fail(program);
                break;
            case LifecycleAction.Withdraw:
                block.Withdraw(program);
                break;
            case LifecycleAction.Cancel:
                block.Cancel(program);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown lifecycle action.");
        }
    }
}