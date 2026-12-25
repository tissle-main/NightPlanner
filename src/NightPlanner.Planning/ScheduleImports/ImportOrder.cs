namespace NightPlanner.Planning.ScheduleImports;

internal static class ImportOrder
{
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
    public static int ByTelescope(ImportedAssignment first, ImportedAssignment second)
    {
        int byTelescope = first.TelescopeId.CompareTo(second.TelescopeId);
        return byTelescope != 0 ? byTelescope : CompareTimes(first, second);
    }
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
    public static int ByInstrument(ImportedAssignment first, ImportedAssignment second)
    {
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : CompareTimes(first, second);
    }
    public static int ByInstrumentAndTelescope(ImportedAssignment first, ImportedAssignment second)
    {
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : ByTelescope(first, second);
    }
    public static int ByBlock(ImportedAssignment first, ImportedAssignment second)
    {
        int byBlock = first.BlockId.CompareTo(second.BlockId);
        return byBlock != 0 ? byBlock : first.Index.CompareTo(second.Index);
    }
}