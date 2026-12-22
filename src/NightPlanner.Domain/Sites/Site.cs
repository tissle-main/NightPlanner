using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

public sealed class Site(string name, string timeZoneId)
{
    #region Static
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
    public int Id { get; internal init; }
    public string Name { get; private set; } = Guard.Text(name, Limits.NameMaxLength, ErrorCodes.SiteNameInvalid, "Site name");
    public string TimeZoneId { get; private set; } = RequireTimeZone(timeZoneId);
    #endregion
}