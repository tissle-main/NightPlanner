namespace NightPlanner.Api.Persistence.Configurations;

/// <summary>Column lengths that exist only in the database.</summary>
/// <remarks>Lengths of domain values come from <see cref="NightPlanner.Domain.Common.Limits"/>.</remarks>
internal static class ColumnLengths
{
    public const int EnumName = 16;
    public const int ProgramCategory = 1;
}