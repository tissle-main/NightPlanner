using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Persistence;

/// <summary>Row lock of a single program.</summary>
internal static class ProgramLock
{
    /// <summary>Locks the program until the end of the transaction.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public static async Task LockProgramAsync(this AppDbContext db, int programId, CancellationToken cancellationToken)
    {
        //Serialises the changes of one program's dependency graph until the current transaction ends:
        //two changes that are valid on their own can form a cycle together.
        IQueryable<ScienceProgram> locked = db.Programs.FromSql($"SELECT * FROM programs WHERE id = {programId} FOR NO KEY UPDATE");
        _ = await locked.AsNoTracking().ToListAsync(cancellationToken);
    }
}