namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Settings of authentication.</summary>
internal sealed class AuthOptions
{
    #region Static
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Auth";

    /// <summary>Lifetime of a token when none is configured, in minutes.</summary>
    public const int DefaultTokenLifetimeMinutes = 480;
    #endregion

    #region Instance
    /// <summary>Secret key of the tokens; a random one is used when it is not set.</summary>
    public string? SigningKey { get; init; }

    /// <summary>Whether demo users can get tokens.</summary>
    public bool DemoUsersEnabled { get; init; }

    /// <summary>Lifetime of a token, in minutes.</summary>
    public int TokenLifetimeMinutes { get; init; } = DefaultTokenLifetimeMinutes;
    #endregion
}