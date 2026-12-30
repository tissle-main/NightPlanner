namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Orders of assignments used by the import.</summary>
/// <remarks>Every order is complete, so the result does not depend on the initial order.</remarks>
internal static class ImportOrder
{
    /// <summary>Compares by block, telescope, instrument and position in the file.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    private static int CompareKeys(ImportedAssignment first, ImportedAssignment second)
    {
        int byBlock = first.BlockId.CompareTo(second.BlockId);
        if(byBlock != 0)
        {
            return byBlock;
        }
        int byTelescope = first.TelescopeId.CompareTo(second.TelescopeId);
        if(byTelescope != 0)
        {
            return byTelescope;
        }
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : first.Index.CompareTo(second.Index);
    }

    /// <summary>Compares by start, then by end.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    private static int CompareTimes(ImportedAssignment first, ImportedAssignment second)
    {
        int byStart = first.CompareStart(second);
        if(byStart != 0)
        {
            return byStart;
        }
        int byEnd = first.CompareEnd(second);
        return byEnd != 0 ? byEnd : CompareKeys(first, second);
    }

    /// <summary>Compares by telescope, then by time.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    public static int ByTelescope(ImportedAssignment first, ImportedAssignment second)
    {
        int byTelescope = first.TelescopeId.CompareTo(second.TelescopeId);
        return byTelescope != 0 ? byTelescope : CompareTimes(first, second);
    }

    /// <summary>Compares by telescope, then by end.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    public static int ByTelescopeAndEnd(ImportedAssignment first, ImportedAssignment second)
    {
        int byTelescope = first.TelescopeId.CompareTo(second.TelescopeId);
        if(byTelescope != 0)
        {
            return byTelescope;
        }
        int byEnd = first.CompareEnd(second);
        return byEnd != 0 ? byEnd : CompareTimes(first, second);
    }

    /// <summary>Compares by instrument, then by time.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    public static int ByInstrument(ImportedAssignment first, ImportedAssignment second)
    {
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : CompareTimes(first, second);
    }

    /// <summary>Compares by instrument, then by telescope and time.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    public static int ByInstrumentAndTelescope(ImportedAssignment first, ImportedAssignment second)
    {
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : ByTelescope(first, second);
    }

    /// <summary>Compares by block, then by position in the file.</summary>
    /// <param name="first">First assignment.</param>
    /// <param name="second">Second assignment.</param>
    /// <returns>A negative number if the first one goes earlier, a positive one if it goes later, or zero if they are equal.</returns>
    public static int ByBlock(ImportedAssignment first, ImportedAssignment second)
    {
        int byBlock = first.BlockId.CompareTo(second.BlockId);
        return byBlock != 0 ? byBlock : first.Index.CompareTo(second.Index);
    }
}