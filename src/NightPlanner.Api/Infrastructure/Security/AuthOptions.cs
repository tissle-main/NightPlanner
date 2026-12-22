namespace NightPlanner.Api.Infrastructure.Security;

internal sealed class AuthOptions
{
    #region Static
    public const string SectionName = "Auth";
    public const int DefaultTokenLifetimeMinutes = 480;
    #endregion

    #region Instance
    public string? SigningKey { get; init; }
    public bool DemoUsersEnabled { get; init; }
    public int TokenLifetimeMinutes { get; init; } = DefaultTokenLifetimeMinutes;
    #endregion
}