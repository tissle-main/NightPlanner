using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.ObservationBlocks;

public static class WithdrawalCascade
{
    public static Withdrawal Apply(ObservationBlock withdrawn, IEnumerable<ObservationBlock> dependents, ScienceProgram program)
    {
        //Dependencies never leave a program, so all the released minutes belong to it.
        int reservedBefore = program.ReservedMinutes;
        withdrawn.Withdraw(program);
        List<ObservationBlock> cancelled = dependents.Where(d => d.IsNotStarted).ToList();
        foreach(ObservationBlock dependent in cancelled)
        {
            dependent.Cancel(program);
        }
        return new Withdrawal(cancelled, reservedBefore - program.ReservedMinutes);
    }
}