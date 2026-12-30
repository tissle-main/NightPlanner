using Microsoft.AspNetCore.Authorization;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Requires the user to be the principal investigator of the program.</summary>
internal sealed class ProgramOwnerRequirement : IAuthorizationRequirement;