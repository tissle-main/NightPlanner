namespace NightPlanner.DataGen.Internal;

internal sealed record SiteProfile(string Name, string TimeZoneId, int NightStartMinute, int NightMinutes, int Latitude);