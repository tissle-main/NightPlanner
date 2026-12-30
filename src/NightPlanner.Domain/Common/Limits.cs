namespace NightPlanner.Domain.Common;

/// <summary>Limits shared by several domain types.</summary>
public static class Limits
{
    /// <summary>Longest name of a site, telescope, instrument, target or program, in characters.</summary>
    public const int NameMaxLength = 100;

    /// <summary>Longest external identifier, such as a user or a time zone, in characters.</summary>
    public const int IdentifierMaxLength = 64;

    /// <summary>Smallest percentage.</summary>
    public const decimal PercentMin = 0m;

    /// <summary>Largest percentage.</summary>
    public const decimal PercentMax = 100m;
}