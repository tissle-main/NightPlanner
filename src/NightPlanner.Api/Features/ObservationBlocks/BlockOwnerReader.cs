using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Finds out who owns a block.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisAuthorization">Checks the rights of the user.</param>
internal sealed class BlockOwnerReader(AppDbContext thisDb, IAuthorizationService thisAuthorization)
{
    /// <summary>Returns the owner of the block.</summary>
    /// <param name="blockId">Identifier of the observation block.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The owner of the block.</returns>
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