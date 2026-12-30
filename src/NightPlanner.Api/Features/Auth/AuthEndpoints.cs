using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Auth;

/// <summary>Endpoints that issue tokens to demo users.</summary>
internal sealed partial class AuthEndpoints
{
    #region Static
    /// <summary>The requested demo user does not exist.</summary>
    public const string DemoUserUnknownCode = "demo_user_unknown";

    /// <summary>Logs an issued token without its value.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="userId">Identifier of the user who gets the token.</param>
    /// <param name="role">Role of the user.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Issued a demo token for user {UserId} with role {Role}")]
    private static partial void LogIssued(ILogger logger, string userId, string role);

    /// <summary>Returns the available demo users.</summary>
    /// <returns>Response 200 with the demo users.</returns>
    private static Ok<IReadOnlyList<DemoUser>> GetDemoUsers()
    {
        return TypedResults.Ok(DemoUsers.All);
    }

    /// <summary>Issues a token to a demo user.</summary>
    /// <param name="request">Body of the request.</param>
    /// <param name="issuer">Issues the tokens.</param>
    /// <param name="logger">Logger to write to.</param>
    /// <returns>Response 200 with the token, or an error response.</returns>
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

    /// <summary>Maps the endpoints of this class when demo users are enabled.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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