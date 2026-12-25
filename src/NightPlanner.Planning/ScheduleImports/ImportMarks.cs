namespace NightPlanner.Planning.ScheduleImports;

[Flags]
internal enum ImportMarks : byte
{
    None = 0,
    AlreadyArchived = 1,
    ArchiveConflict = 2,
    TelescopeOverlap = 4,
    InstrumentOverlap = 8,
    Duplicate = 16,
    FileConflict = TelescopeOverlap | InstrumentOverlap | Duplicate,
    Conflict = ArchiveConflict | FileConflict,
}