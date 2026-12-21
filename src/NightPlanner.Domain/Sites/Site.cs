using NightPlanner.Domain.Common;

namespace NightPlanner.Domain.Sites;

public sealed class Site(string name, string timeZoneId)
{
    #region Static
    private static string RequireName(string name)
    {
        if(string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("site_name_required", "Site name is required.");
        }
        return name.Trim();
    }
    private static string RequireTimeZone(string timeZoneId)
    {
        if(!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            throw new DomainException("site_time_zone_unknown", $"Time zone '{timeZoneId}' is unknown.");
        }
        return timeZoneId;
    }
    #endregion

    #region Instance
    public int Id { get; private set; }
    public string Name { get; private set; } = RequireName(name);
    public string TimeZoneId { get; private set; } = RequireTimeZone(timeZoneId);
    #endregion
}