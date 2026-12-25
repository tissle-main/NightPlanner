using NightPlanner.Domain.Archive;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class NaiveArchiveImport
{
    private static bool AreOverlapping(DateTimeOffset start, DateTimeOffset end, DateTimeOffset otherStart, DateTimeOffset otherEnd)
    {
        return start < otherEnd && otherStart < end;
    }
    private static bool IsInstrumentConflict(ImportedAssignment first, ImportedAssignment second)
    {
        return first.InstrumentId == second.InstrumentId
            && first.TelescopeId != second.TelescopeId
            && AreOverlapping(first.Start, first.End, second.Start, second.End);
    }
    private static bool IsTelescopeConflict(ImportedAssignment first, ImportedAssignment second)
    {
        return first.TelescopeId == second.TelescopeId && AreOverlapping(first.Start, first.End, second.Start, second.End);
    }
    private static List<ImportedAssignment> WithoutPairs(
        List<ImportedAssignment> assignments,
        Func<ImportedAssignment, ImportedAssignment, bool> isConflict
    )
    {
        return assignments.Where(a => !assignments.Any(b => a.Index != b.Index && isConflict(a, b))).ToList();
    }
    private static int CountMost(ImportedAssignment[] assignments)
    {
        int most = 0;
        for(int subset = 0; subset < 1 << assignments.Length; subset++)
        {
            ImportedAssignment[] chosen = assignments.Where((_, i) => (subset & (1 << i)) != 0).ToArray();
            if(IsBetter(chosen))
            {
                most = chosen.Length;
            }
        }
        return most;

        bool IsBetter(ImportedAssignment[] chosen)
        {
            return chosen.Length > most && IsFree(chosen);
        }

        static bool IsFree(ImportedAssignment[] chosen)
        {
            return !chosen.Any(a => chosen.Any(b => a.Index != b.Index && IsTelescopeConflict(a, b)));
        }
    }
    public static bool IsArchived(ImportedAssignment assignment, IReadOnlyList<ArchivedAssignment> archive)
    {
        return archive.Any(a =>
        {
            bool hasSameKeys = a.ObservationBlockId == assignment.BlockId && a.TelescopeId == assignment.TelescopeId;
            bool hasSameTimes = a.Start == assignment.Start && a.End == assignment.End;
            return hasSameKeys && a.InstrumentId == assignment.InstrumentId && hasSameTimes;
        });
    }
    public static bool IsArchiveConflict(ImportedAssignment assignment, IReadOnlyList<ArchivedAssignment> archive)
    {
        return !IsArchived(assignment, archive) && archive.Any(a =>
        {
            bool sharesResource = a.TelescopeId == assignment.TelescopeId || a.InstrumentId == assignment.InstrumentId;
            bool isOverlapping = sharesResource && AreOverlapping(assignment.Start, assignment.End, a.Start, a.End);
            return a.ObservationBlockId == assignment.BlockId || isOverlapping;
        });
    }
    public static List<ImportedAssignment> WithoutConflicts(ImportedAssignment[] file, IReadOnlyList<ArchivedAssignment> archive)
    {
        List<ImportedAssignment> free = WithoutPairs(
            assignments: file.Where(a => !IsArchived(a, archive)).ToList(),
            isConflict: static bool(ImportedAssignment a, ImportedAssignment b) =>
            {
                return a.BlockId == b.BlockId || IsInstrumentConflict(a, b) || IsTelescopeConflict(a, b);
            }
        );
        return free.Where(a => !IsArchiveConflict(a, archive)).ToList();
    }
    public static int CountMostKept(ImportedAssignment[] file, IReadOnlyList<ArchivedAssignment> archive)
    {
        List<ImportedAssignment> candidates = WithoutPairs(
            assignments: file.Where(a => !IsArchived(a, archive) && !IsArchiveConflict(a, archive)).ToList(),
            isConflict: static bool(ImportedAssignment a, ImportedAssignment b) =>
            {
                return a.BlockId == b.BlockId || IsInstrumentConflict(a, b);
            }
        );
        return candidates.GroupBy(a => a.TelescopeId).Sum(g => CountMost(g.ToArray()));
    }
}