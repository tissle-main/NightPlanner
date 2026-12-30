namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Problems of an imported assignment.</summary>
[Flags]
internal enum ImportMarks : byte
{
    /// <summary>No problems.</summary>
    None = 0,

    /// <summary>The same assignment is already in the archive.</summary>
    AlreadyArchived = 1,

    /// <summary>Contradicts the archive.</summary>
    ArchiveConflict = 2,

    /// <summary>Overlaps another record on the same telescope.</summary>
    TelescopeOverlap = 4,

    /// <summary>Overlaps another record with the same instrument on another telescope.</summary>
    InstrumentOverlap = 8,

    /// <summary>The block occurs in the file more than once.</summary>
    Duplicate = 16,

    /// <summary>Any conflict within the file.</summary>
    FileConflict = TelescopeOverlap | InstrumentOverlap | Duplicate,

    /// <summary>Any conflict, within the file or with the archive.</summary>
    Conflict = ArchiveConflict | FileConflict,
}