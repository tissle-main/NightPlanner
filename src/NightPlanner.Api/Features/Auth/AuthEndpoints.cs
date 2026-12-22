using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Auth;

internal sealed partial class AuthEndpoints
{
    #region Static
    public const string DemoUserUnknownCode = "demo_user_unknown";

    [LoggerMessage(Level = LogLevel.Information, Message = "Issued a demo token for user {UserId} with role {Role}")]
    private static partial void LogIssued(ILogger logger, string userId, string role);
    private static Ok<IReadOnlyList<DemoUser>> GetDemoUsers()
    {
        return TypedResults.Ok(DemoUsers.All);
    }
    private static Results<Ok<TokenResponse>, ProblemHttpResult> CreateToken(
        TokenRequest request,
        TokenIssuer issuer,
        ILogger<AuthEndpoints> logger
    )
    {
        DemoUser? user = DemoUsers.All.SingleOrDefault(u => u.UserId == request.UserId);
        if(user is null)
        {
            return ProblemResults.Invalid(DemoUserUnknownCode, "There is no demo user with this ID.");
        }
        AccessToken token = issuer.Issue(user.UserId, user.Role);
        LogIssued(logger, user.UserId, user.Role);
        return TypedResults.Ok(new TokenResponse(token.Value, JwtBearerDefaults.AuthenticationScheme, token.ExpiresAt));
    }
    public static IEndpointRouteBuilder MapAuthEndpoints(IEndpointRouteBuilder app)
    {
        AuthOptions options = app.ServiceProvider.GetRequiredService<IOptions<AuthOptions>>().Value;
        if(!options.DemoUsersEnabled)
        {
            return app;
        }
        RouteGroupBuilder group = app.MapGroup("/api/auth").WithTags("Auth").AllowAnonymous();
        group.MapGet("/demo-users", GetDemoUsers);
        RouteHandlerBuilder token = group.MapPost("/token", CreateToken);
        token.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        return app;
    }
    #endregion
}