using NightPlanner.Domain.Programs;

namespace NightPlanner.Domain.ObservationBlocks;

/// <summary>Withdraws a block together with everything that depends on it.</summary>
public static class WithdrawalCascade
{
    /// <summary>Withdraws the block and cancels its dependents that have not started.</summary>
    /// <param name="withdrawn">Block that the user withdraws.</param>
    /// <param name="dependents">Blocks that directly or indirectly depend on the withdrawn one.</param>
    /// <param name="program">Program that owns the blocks.</param>
    /// <returns>The blocks that were cancelled and the released minutes.</returns>
    /// <exception cref="Common.DomainException">The block cannot be withdrawn in its current status or belongs to another program.</exception>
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