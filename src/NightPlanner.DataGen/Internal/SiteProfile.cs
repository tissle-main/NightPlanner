namespace NightPlanner.DataGen.Internal;

/// <summary>Properties of a real site that the data is modelled on.</summary>
/// <param name="Name">Name of the site.</param>
/// <param name="TimeZoneId">Time zone of the site.</param>
/// <param name="NightStartMinute">Start of the night, in minutes after midnight UTC; can be more than a day.</param>
/// <param name="NightMinutes">Length of the night, in minutes.</param>
/// <param name="Latitude">Latitude, in degrees.</param>
internal sealed record SiteProfile(string Name, string TimeZoneId, int NightStartMinute, int NightMinutes, int Latitude);