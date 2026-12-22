using Microsoft.AspNetCore.Authorization;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Infrastructure.Security;

internal sealed class ProgramOwnerHandler : AuthorizationHandler<ProgramOwnerRequirement, ScienceProgram>
{
    #region Base
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ProgramOwnerRequirement requirement,
        ScienceProgram resource
    )
    {
        if(context.User.Identity?.Name == resource.PrincipalInvestigatorId)
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
    #endregion
}