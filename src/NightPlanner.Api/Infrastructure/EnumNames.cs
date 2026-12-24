namespace NightPlanner.Api.Infrastructure;

internal static class EnumNames
{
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