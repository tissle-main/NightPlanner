namespace NightPlanner.Domain.Common;

public static class Capabilities
{
    //Sorted and distinct, so equal sets are stored identically and comparisons stay deterministic.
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