using System.Text.RegularExpressions;

namespace NightPlanner.Domain.Common;

/// <summary>Capabilities of instruments and requirements of observation blocks, such as imaging, filter:R or slit:1.0.</summary>
/// <remarks>
/// A capability is a kind in lowercase, optionally followed by a colon and a parameter. The parameter keeps its case,
/// because filter:R (Johnson R) and filter:r (SDSS r) are different filters. The set of values is data of the observatory,
/// so it is validated by format rather than against a fixed list.
/// </remarks>
public static partial class Capabilities
{
    public const int NameMaxLength = 64;
    public const string Format = "kind or kind:parameter, where kind is lowercase letters, digits and hyphens starting with a letter, and parameter is letters, digits, '.', '+', '_' or '-'";

    [GeneratedRegex("^[a-z][a-z0-9-]*(?::[A-Za-z0-9][A-Za-z0-9.+_-]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatRegex();

    /// <summary>Trims and validates capabilities and returns them as a sorted set without duplicates.</summary>
    /// <remarks>Sorting makes equal sets stored identically and keeps comparisons deterministic.</remarks>
    internal static string[] Normalize(IEnumerable<string> capabilities, string code)
    {
        SortedSet<string> normalized = new(StringComparer.Ordinal);
        foreach(string capability in capabilities)
        {
            string trimmed = Guard.Text(capability, NameMaxLength, code, "Capability");
            if(!FormatRegex().IsMatch(trimmed))
            {
                throw new DomainException(code, $"Capability '{trimmed}' must be {Format}.");
            }
            normalized.Add(trimmed);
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