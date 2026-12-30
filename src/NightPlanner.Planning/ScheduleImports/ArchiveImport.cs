using NightPlanner.Domain.Archive;

namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Compares an imported file with the archive and chooses what to save.</summary>
/// <param name="thisCollector">Checked records of the file.</param>
/// <param name="thisLimit">Largest number of items in each list of the report.</param>
public sealed class ArchiveImport(ImportCollector thisCollector, int thisLimit)
{
    #region Static
    /// <summary>Moves the largest possible set of assignments that do not overlap on any telescope to the front and returns its size.</summary>
    /// <param name="assignments">Assignments to choose from; their order in the segment changes.</param>
    /// <returns>Number of the kept assignments at the beginning of the segment.</returns>
    private static int KeepMost(ArraySegment<ImportedAssignment> assignments)
    {
        //Whatever ends first leaves the most time for the rest, so taking it never costs a record.
        assignments.AsSpan().Sort(ImportOrder.ByTelescopeAndEnd);
        int kept = 0;
        for(int i = 0; i < assignments.Count; i++)
        {
            ImportedAssignment current = assignments[i];
            if(IsFree(current))
            {
                assignments[kept++] = current;
            }
        }
        return kept;

        bool IsFree(ImportedAssignment current)
        {
            return kept == 0 || assignments[kept - 1].TelescopeId != current.TelescopeId || assignments[kept - 1].End <= current.Start;
        }
    }
    #endregion

    #region Instance
    /// <summary>Marks of the records by their position in the file.</summary>
    private readonly ImportMarks[] marks = new ImportMarks[thisCollector.RecordCount];

    /// <summary>First conflicts with the archive, for the report.</summary>
    private readonly List<ArchiveConflict> firstConflicts = [];

    /// <summary>Number of all the conflicts with the archive.</summary>
    private int conflictCount;

    /// <summary>Number of records that are already in the archive.</summary>
    private int alreadyArchivedCount;

    /// <summary>Tells whether the record has any of the marks.</summary>
    /// <param name="assignment">Assignment to check.</param>
    /// <param name="searched">Marks to look for.</param>
    /// <returns><c>true</c> if the record has any of the marks; otherwise, <c>false</c>.</returns>
    private bool Has(ImportedAssignment assignment, ImportMarks searched)
    {
        return (this.marks[assignment.Index] & searched) != ImportMarks.None;
    }

    /// <summary>Marks a conflict with the archive; every record is counted once.</summary>
    /// <param name="imported">Imported record.</param>
    /// <param name="archived">Archived observation that it conflicts with.</param>
    private void MarkConflict(ImportedAssignment imported, ArchivedAssignment archived)
    {
        if(Has(imported, ImportMarks.ArchiveConflict))
        {
            return;
        }
        this.marks[imported.Index] |= ImportMarks.ArchiveConflict;
        this.conflictCount++;
        if(this.firstConflicts.Count < thisLimit)
        {
            this.firstConflicts.Add(new ArchiveConflict(imported, archived));
        }
    }

    /// <summary>Walks through the imported and archived assignments together and compares the ones that can be related.</summary>
    /// <param name="archive">Archived observations in the same order as the valid records.</param>
    /// <param name="isPassed">Tells whether the archived observation is before the record, so that the next one has to be read.</param>
    /// <param name="compare">Compares two observations that can be related.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task CompareAsync(
        IAsyncEnumerable<ArchivedAssignment> archive,
        Func<ImportedAssignment, ArchivedAssignment, bool> isPassed,
        Action<ImportedAssignment, ArchivedAssignment> compare,
        CancellationToken cancellationToken
    )
    {
        //Both sides have the same order, so each is read once and only one archived assignment is held in memory. Archived assignments of
        //one telescope or instrument never overlap: the first that has not ended by the start of a record is the only one to look at.
        await using IAsyncEnumerator<ArchivedAssignment> archived = archive.GetAsyncEnumerator(cancellationToken);
        bool hasArchived = await archived.MoveNextAsync();
        for(int i = 0; HasBoth(i); i++)
        {
            ImportedAssignment imported = thisCollector.Valid[i];
            if(Has(imported, ImportMarks.AlreadyArchived))
            {
                continue;
            }
            while(IsBehind(imported))
            {
                hasArchived = await archived.MoveNextAsync();
            }
            if(hasArchived)
            {
                compare(imported, archived.Current);
            }
        }

        bool HasBoth(int index)
        {
            return index < thisCollector.Valid.Count && hasArchived;
        }

        bool IsBehind(ImportedAssignment imported)
        {
            return hasArchived && isPassed(imported, archived.Current);
        }
    }

    /// <summary>Moves the assignments without the given marks to the front and returns them.</summary>
    /// <param name="assignments">Assignments to choose from; their order in the segment changes.</param>
    /// <param name="excluded">Marks of the assignments to leave out.</param>
    /// <returns>The beginning of the segment with the assignments that stay.</returns>
    private ArraySegment<ImportedAssignment> Without(ArraySegment<ImportedAssignment> assignments, ImportMarks excluded)
    {
        int count = 0;
        for(int i = 0; i < assignments.Count; i++)
        {
            if(!Has(assignments[i], excluded))
            {
                assignments[count++] = assignments[i];
            }
        }
        return assignments[..count];
    }

    /// <summary>Returns as many assignments without conflicts as this method can keep.</summary>
    /// <returns>As many assignments without conflicts as this method can keep.</returns>
    private ArraySegment<ImportedAssignment> SelectMost()
    {
        ArraySegment<ImportedAssignment> candidates = Without(thisCollector.Valid, ImportMarks.AlreadyArchived | ImportMarks.ArchiveConflict);
        ConflictMarking.MarkInstruments(candidates, this.marks);
        ConflictMarking.MarkDuplicates(candidates, this.marks);
        ArraySegment<ImportedAssignment> remaining = Without(candidates, ImportMarks.InstrumentOverlap | ImportMarks.Duplicate);
        return remaining[..KeepMost(remaining)];
    }

    /// <summary>Returns only the assignments that take part in no conflict.</summary>
    /// <returns>Only the assignments that take part in no conflict.</returns>
    private ArraySegment<ImportedAssignment> SelectWithoutConflicts()
    {
        ArraySegment<ImportedAssignment> candidates = Without(thisCollector.Valid, ImportMarks.AlreadyArchived);
        ConflictMarking.MarkInstruments(candidates, this.marks);
        ConflictMarking.MarkDuplicates(candidates, this.marks);
        ConflictMarking.MarkTelescopes(candidates, this.marks);
        return Without(candidates, ImportMarks.Conflict);
    }

    /// <summary>Finds records that are already archived or whose block is archived with another place or time.</summary>
    /// <param name="archiveByBlock">Archived observations, ordered by block.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task CompareBlocksAsync(IAsyncEnumerable<ArchivedAssignment> archiveByBlock, CancellationToken cancellationToken)
    {
        //Has to be the first comparison: a record that is already in the archive must not conflict with itself.
        thisCollector.Valid.AsSpan().Sort(ImportOrder.ByBlock);
        await CompareAsync(archiveByBlock, IsPassed, Compare, cancellationToken);

        static bool IsPassed(ImportedAssignment imported, ArchivedAssignment archived)
        {
            return archived.ObservationBlockId < imported.BlockId;
        }

        static bool IsSame(ImportedAssignment imported, ArchivedAssignment archived)
        {
            bool hasSameResources = imported.TelescopeId == archived.TelescopeId && imported.InstrumentId == archived.InstrumentId;
            return hasSameResources && imported.Start == archived.Start && imported.End == archived.End;
        }

        void Compare(ImportedAssignment imported, ArchivedAssignment archived)
        {
            if(archived.ObservationBlockId != imported.BlockId)
            {
                return;
            }
            if(IsSame(imported, archived))
            {
                this.marks[imported.Index] |= ImportMarks.AlreadyArchived;
                this.alreadyArchivedCount++;
                return;
            }
            MarkConflict(imported, archived);
        }
    }

    /// <summary>Finds overlaps with archived observations of the same telescope.</summary>
    /// <param name="archiveByTelescope">Archived observations, ordered by telescope and time.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task CompareTelescopesAsync(IAsyncEnumerable<ArchivedAssignment> archiveByTelescope, CancellationToken cancellationToken)
    {
        thisCollector.Valid.AsSpan().Sort(ImportOrder.ByTelescope);
        await CompareAsync(archiveByTelescope, IsPassed, Compare, cancellationToken);

        static bool IsPassed(ImportedAssignment imported, ArchivedAssignment archived)
        {
            return archived.TelescopeId < imported.TelescopeId || (archived.TelescopeId == imported.TelescopeId && archived.End <= imported.Start);
        }

        void Compare(ImportedAssignment imported, ArchivedAssignment archived)
        {
            if(IsOverlapping(imported, archived))
            {
                MarkConflict(imported, archived);
            }
        }

        static bool IsOverlapping(ImportedAssignment imported, ArchivedAssignment archived)
        {
            return archived.TelescopeId == imported.TelescopeId && archived.Start < imported.End;
        }
    }

    /// <summary>Finds overlaps with archived observations of the same instrument.</summary>
    /// <param name="archiveByInstrument">Archived observations, ordered by instrument and time.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task CompareInstrumentsAsync(IAsyncEnumerable<ArchivedAssignment> archiveByInstrument, CancellationToken cancellationToken)
    {
        //An overlap on the same telescope is a conflict as well, so the telescopes need not be told apart.
        thisCollector.Valid.AsSpan().Sort(ImportOrder.ByInstrument);
        await CompareAsync(archiveByInstrument, IsPassed, Compare, cancellationToken);

        static bool IsPassed(ImportedAssignment imported, ArchivedAssignment archived)
        {
            bool hasEnded = archived.InstrumentId == imported.InstrumentId && archived.End <= imported.Start;
            return archived.InstrumentId < imported.InstrumentId || hasEnded;
        }

        void Compare(ImportedAssignment imported, ArchivedAssignment archived)
        {
            if(IsOverlapping(imported, archived))
            {
                MarkConflict(imported, archived);
            }
        }

        static bool IsOverlapping(ImportedAssignment imported, ArchivedAssignment archived)
        {
            return archived.InstrumentId == imported.InstrumentId && archived.Start < imported.End;
        }
    }

    /// <summary>Chooses the assignments to save according to the policy; has to be called after the comparisons.</summary>
    /// <param name="policy">Policy for conflicts.</param>
    /// <returns>The assignments to save with the found conflicts.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The policy is unknown.</exception>
    public ArchiveImportResult Select(ImportPolicy policy)
    {
        //The report covers the whole file, so it is made before the selection, which reuses the same array.
        ImportReport report = ScheduleImportChecker.Report(thisCollector, thisLimit);
        int newCount = report.ValidCount - this.alreadyArchivedCount;
        ArraySegment<ImportedAssignment> kept = policy switch
        {
            ImportPolicy.MaximizeKept => SelectMost(),
            ImportPolicy.RejectAll or ImportPolicy.SkipConflicting => SelectWithoutConflicts(),
            _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown import policy."),
        };
        bool isRejected = policy == ImportPolicy.RejectAll && kept.Count < newCount;
        return new ArchiveImportResult(
            Report: report,
            ArchiveConflicts: new Excerpt<ArchiveConflict>(this.conflictCount, this.firstConflicts),
            AlreadyArchivedCount: this.alreadyArchivedCount,
            IsRejected: isRejected,
            Kept: isRejected ? kept[..0] : kept
        );
    }
    #endregion
}