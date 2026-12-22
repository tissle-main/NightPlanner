using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

internal static class ApiSecurity
{
    private static void ConfigureBearer(JwtBearerOptions options, JwtSigningKey signingKey, TimeProvider timeProvider)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = TokenIssuer.Issuer,
            ValidAudience = TokenIssuer.Audience,
            IssuerSigningKey = signingKey.Key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = ApiClaims.UserId,
            RoleClaimType = ApiClaims.Role,

            //The default validator reads the system clock instead of TimeProvider.
            LifetimeValidator = bool(DateTime? notBefore, DateTime? expires, SecurityToken _, TokenValidationParameters _) =>
            {
                DateTime now = timeProvider.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore <= now) && expires > now;
            },
        };
    }

    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.AddSingleton<JwtSigningKey>();
        services.AddSingleton<TokenIssuer>();
        services.AddSingleton<IAuthorizationHandler, ProgramOwnerHandler>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<JwtSigningKey, TimeProvider>(ConfigureBearer);
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }
    public static IApplicationBuilder UseApiSecurity(this IApplicationBuilder app)
    {
        //Resolved here so that an invalid key stops the startup, not the first request.
        _ = app.ApplicationServices.GetRequiredService<JwtSigningKey>();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}