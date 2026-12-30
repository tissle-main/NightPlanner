namespace NightPlanner.Api.Infrastructure;

/// <summary>Reads enumeration values from their names.</summary>
internal static class EnumNames
{
    /// <summary>Returns the value with this name in any letter case, or null when there is none.</summary>
    /// <typeparam name="TEnum">Enumeration to read.</typeparam>
    /// <param name="name">Name to read; null when it is not given.</param>
    /// <returns>The value, or null when there is no such name.</returns>
    public static TEnum? Parse<TEnum>(string name) where TEnum : struct, Enum
    {
        //Unlike Enum.TryParse, this does not accept numbers and lists of names.
        foreach(TEnum value in Enum.GetValues<TEnum>())
        {
            if(string.Equals(value.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }
        return null;
    }
}