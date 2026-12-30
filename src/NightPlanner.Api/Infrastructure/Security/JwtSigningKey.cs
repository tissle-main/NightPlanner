using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

/// <summary>Key that signs and validates tokens.</summary>
/// <param name="options">Settings of authentication.</param>
/// <param name="logger">Logger to write to.</param>
internal sealed partial class JwtSigningKey(IOptions<AuthOptions> options, ILogger<JwtSigningKey> logger)
{
    #region Static
    /// <summary>Shortest key, in bytes.</summary>
    public const int MinSizeBytes = 32;

    /// <summary>Logs that a random key is used.</summary>
    /// <param name="logger">Logger to write to.</param>
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Auth:SigningKey is not configured; using a random key, so tokens stop working after a restart"
    )]
    private static partial void LogRandomKey(ILogger logger);

    /// <summary>Creates the key from the configuration, or a random one when it is not configured.</summary>
    /// <param name="configured">Key from the configuration; null when it is not set.</param>
    /// <param name="logger">Logger to write to.</param>
    /// <returns>The key for signing and validating tokens.</returns>
    /// <exception cref="InvalidOperationException">The configured key is too short.</exception>
    private static SymmetricSecurityKey Create(string? configured, ILogger logger)
    {
        if(string.IsNullOrEmpty(configured))
        {
            LogRandomKey(logger);
            return new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(MinSizeBytes));
        }
        byte[] bytes = Encoding.UTF8.GetBytes(configured);
        if(bytes.Length < MinSizeBytes)
        {
            throw new InvalidOperationException(FormattableString.Invariant($"Auth:SigningKey must be at least {MinSizeBytes} bytes long."));
        }
        return new SymmetricSecurityKey(bytes);
    }
    #endregion

    #region Instance
    /// <summary>Key used for all the tokens.</summary>
    public SymmetricSecurityKey Key { get; } = Create(options.Value.SigningKey, logger);
    #endregion
}