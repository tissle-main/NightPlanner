using Microsoft.AspNetCore.Authorization;

namespace NightPlanner.Api.Infrastructure.Security;

internal sealed class ProgramOwnerRequirement : IAuthorizationRequirement;