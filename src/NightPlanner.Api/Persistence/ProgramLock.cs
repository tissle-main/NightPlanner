using Microsoft.EntityFrameworkCore;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Persistence;

internal static class ProgramLock
{
    public static async Task LockProgramAsync(this AppDbContext db, int programId, CancellationToken cancellationToken)
    {
        //Serialises the changes of one program's dependency graph until the current transaction ends:
        //two changes that are valid on their own can form a cycle together.
        IQueryable<ScienceProgram> locked = db.Programs.FromSql($"SELECT * FROM programs WHERE id = {programId} FOR NO KEY UPDATE");
        _ = await locked.AsNoTracking().ToListAsync(cancellationToken);
    }
}