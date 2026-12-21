namespace NightPlanner.Domain.Common;

/// <summary>Bounds shared by several entities.</summary>
/// <remarks>The persistence layer builds column lengths and check constraints from these values, so the domain and the database cannot drift apart.</remarks>
public static class Limits
{
    public const int NameMaxLength = 100;
    public const int IdentifierMaxLength = 64;
    public const decimal PercentMin = 0m;
    public const decimal PercentMax = 100m;
}