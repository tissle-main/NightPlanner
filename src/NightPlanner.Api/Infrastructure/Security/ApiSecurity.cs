using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Setup of authentication and authorization.</summary>
internal static class ApiSecurity
{
    /// <summary>Sets how tokens are validated.</summary>
    /// <param name="options">Settings to fill in.</param>
    /// <param name="signingKey">Key that signs and validates tokens.</param>
    /// <param name="timeProvider">Source of the current time.</param>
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

    /// <summary>Registers the security services; every endpoint requires a token unless it allows anonymous access.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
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

    /// <summary>Adds the security to the request pipeline.</summary>
    /// <param name="app">Request pipeline to add to.</param>
    /// <returns>The same pipeline, so that calls can be chained.</returns>
    public static IApplicationBuilder UseApiSecurity(this IApplicationBuilder app)
    {
        //Resolved here so that an invalid key stops the startup, not the first request.
        _ = app.ApplicationServices.GetRequiredService<JwtSigningKey>();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}