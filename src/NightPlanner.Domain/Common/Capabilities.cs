using System.Text.RegularExpressions;

namespace NightPlanner.Domain.Common;

/// <summary>Rules for capability names that connect what a block requires with what an instrument offers.</summary>
public static partial class Capabilities
{
    /// <summary>Longest allowed capability name, in characters.</summary>
    public const int NameMaxLength = 64;

    /// <summary>Description of the name format for error messages.</summary>
    public const string Format = "kind or kind:parameter, where kind is lowercase letters, digits and hyphens starting with a letter, "
        + "and parameter is letters, digits, '.', '+', '_' or '-'";

    /// <summary>Matches a capability name in the <c>kind</c> or <c>kind:parameter</c> format.</summary>
    /// <returns>The compiled regular expression.</returns>
    [GeneratedRegex("^[a-z][a-z0-9-]*(?::[A-Za-z0-9][A-Za-z0-9.+_-]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatRegex();

    /// <summary>Trims and checks capability names and returns them sorted, without duplicates.</summary>
    /// <param name="capabilities">Names to check.</param>
    /// <param name="code">Code of the error to throw when a name is not valid.</param>
    /// <returns>The checked names in ascending order, without duplicates.</returns>
    /// <exception cref="DomainException">A name is blank, too long or has another format.</exception>
    /// <remarks>Equal sets are always stored the same way, whatever order they were entered in.</remarks>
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

    /// <summary>Tells whether every required capability is among the available ones.</summary>
    /// <param name="available">Capabilities to look among.</param>
    /// <param name="required">Capabilities that a single instrument must have.</param>
    /// <returns><c>true</c> if every required capability is among the available ones; otherwise, <c>false</c>.</returns>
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