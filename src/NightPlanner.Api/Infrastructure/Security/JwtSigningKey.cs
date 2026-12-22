using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace NightPlanner.Api.Infrastructure.Security;

internal sealed partial class JwtSigningKey(IOptions<AuthOptions> options, ILogger<JwtSigningKey> logger)
{
    #region Static
    public const int MinSizeBytes = 32;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Auth:SigningKey is not configured; using a random key, so tokens stop working after a restart"
    )]
    private static partial void LogRandomKey(ILogger logger);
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
    public SymmetricSecurityKey Key { get; } = Create(options.Value.SigningKey, logger);
    #endregion
}