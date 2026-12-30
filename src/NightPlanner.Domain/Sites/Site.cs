using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

/// <summary>Observatory site with its telescopes.</summary>
/// <param name="name">Name of the site.</param>
/// <param name="timeZoneId">Time zone that determines the dates of the nights.</param>
public sealed class Site(string name, string timeZoneId)
{
    #region Static
    /// <summary>Requires a time zone known to the system.</summary>
    /// <param name="timeZoneId">Identifier of the time zone to check.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The time zone is too long or unknown.</exception>
    private static string RequireTimeZone(string timeZoneId)
    {
        if(timeZoneId.Length > Limits.IdentifierMaxLength)
        {
            throw new DomainException(ErrorCodes.SiteTimeZoneUnknown, $"Time zone '{timeZoneId}' is too long.");
        }
        if(!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            throw new DomainException(ErrorCodes.SiteTimeZoneUnknown, $"Time zone '{timeZoneId}' is unknown.");
        }
        return timeZoneId;
    }
    #endregion

    #region Instance
    /// <summary>Identifier assigned by the database.</summary>
    public int Id { get; internal init; }

    /// <summary>Name of the site.</summary>
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.SiteNameInvalid, "Site name");

    /// <summary>Time zone that determines the dates of the nights.</summary>
    public string TimeZoneId { get; private set; } = RequireTimeZone(timeZoneId);
    #endregion
}