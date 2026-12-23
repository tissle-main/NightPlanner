using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.ObservationBlocks;

internal sealed class BlockOwnerReader(AppDbContext thisDb, IAuthorizationService thisAuthorization)
{
    public async Task<BlockOwner> FindAsync(int blockId, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        //Neither an unknown block nor a target of opportunity has a program.
        IQueryable<int?> programIds = thisDb.ObservationBlocks.Where(o => o.Id == blockId).Select(o => o.ProgramId);
        if(await programIds.SingleOrDefaultAsync(cancellationToken) is not int programId)
        {
            return new BlockOwner(ProgramId: null, IsCurrentUser: false);
        }
        ScienceProgram program = await thisDb.Programs.AsNoTracking().SingleAsync(p => p.Id == programId, cancellationToken);
        AuthorizationResult access = await thisAuthorization.AuthorizeAsync(user, program, new ProgramOwnerRequirement());
        return new BlockOwner(programId, access.Succeeded);
    }
}