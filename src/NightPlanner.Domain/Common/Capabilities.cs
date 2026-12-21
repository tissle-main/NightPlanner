namespace NightPlanner.Domain.Common;

public static class Capabilities
{
    /// <summary>Trims capabilities and returns them as a sorted set without duplicates.</summary>
    /// <remarks>Sorting makes equal sets stored identically and keeps comparisons deterministic.</remarks>
    internal static string[] Normalize(IEnumerable<string> capabilities, string code)
    {
        SortedSet<string> normalized = new(StringComparer.Ordinal);
        foreach(string capability in capabilities)
        {
            normalized.Add(Guard.NotBlank(capability, code, "Capability"));
        }
        return [.. normalized];
    }
    public static bool Covers(IReadOnlyList<string> available, IReadOnlyList<string> required)
    {
        foreach(string capability in required)
        {
            if(!available.Contains(capability, StringComparer.Ordinal))
            {
                return false;
            }
        }
        return true;
    }
}