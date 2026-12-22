namespace NightPlanner.Planning.ScheduleImports;

internal static class ImportOrder
{
    private static int CompareTimes(ImportedAssignment first, ImportedAssignment second)
    {
        int byStart = first.Start.CompareTo(second.Start);
        if(byStart != 0)
        {
            return byStart;
        }
        int byEnd = first.End.CompareTo(second.End);
        if(byEnd != 0)
        {
            return byEnd;
        }
        return KeyOf(first).CompareTo(KeyOf(second));

        static (int BlockId, int TelescopeId, int InstrumentId, int Index) KeyOf(ImportedAssignment assignment)
        {
            return (assignment.BlockId, assignment.TelescopeId, assignment.InstrumentId, assignment.Index);
        }
    }
    public static int ByTelescope(ImportedAssignment first, ImportedAssignment second)
    {
        int byTelescope = first.TelescopeId.CompareTo(second.TelescopeId);
        return byTelescope != 0 ? byTelescope : CompareTimes(first, second);
    }
    public static int ByInstrument(ImportedAssignment first, ImportedAssignment second)
    {
        int byInstrument = first.InstrumentId.CompareTo(second.InstrumentId);
        return byInstrument != 0 ? byInstrument : CompareTimes(first, second);
    }
}