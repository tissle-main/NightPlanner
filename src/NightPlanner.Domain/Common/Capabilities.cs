using System.Text.RegularExpressions;

namespace NightPlanner.Domain.Common;

public static partial class Capabilities
{
    public const int NameMaxLength = 64;
    public const string Format = "kind or kind:parameter, where kind is lowercase letters, digits and hyphens starting with a letter, "
        + "and parameter is letters, digits, '.', '+', '_' or '-'";

    [GeneratedRegex("^[a-z][a-z0-9-]*(?::[A-Za-z0-9][A-Za-z0-9.+_-]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatRegex();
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
        return normalized.ToArray();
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