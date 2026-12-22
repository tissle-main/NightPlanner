using System.Globalization;
using System.Numerics;

namespace NightPlanner.Domain.Common;

internal static class Guard
{
    private static string? FindUtcMinuteError(DateTimeOffset value)
    {
        if(value.Offset != TimeSpan.Zero)
        {
            return ErrorCodes.TimeNotUtc;
        }
        return value.Ticks % TimeSpan.TicksPerMinute != 0 ? ErrorCodes.TimeNotWholeMinute : null;
    }
    private static bool IsEmpty(DateTimeOffset start, DateTimeOffset end)
    {
        return end <= start;
    }
    public static string NotBlank(string value, string code, string name)
    {
        if(string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, $"{name} is required.");
        }
        return value.Trim();
    }
    public static string Text(string value, int maxLength, string code, string name)
    {
        string trimmed = NotBlank(value, code, name);
        if(trimmed.Length > maxLength)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be at most {maxLength} characters long."));
        }
        return trimmed;
    }
    public static T InRange<T>(T value, T min, T max, string code, string name) where T : INumber<T>
    {
        if(!IsInRange(value, min, max))
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be between {min} and {max}, but was {value}."));
        }
        return value;

        static bool IsInRange(T value, T min, T max)
        {
            return value >= min && value <= max;
        }
    }
    public static T AtLeast<T>(T value, T min, string code, string name) where T : INumber<T>
    {
        if(value < min)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be at least {min}, but was {value}."));
        }
        return value;
    }
    public static T Positive<T>(T value, string code, string name) where T : INumber<T>
    {
        if(value <= T.Zero)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be positive, but was {value}."));
        }
        return value;
    }
    public static TEnum Defined<TEnum>(TEnum value, string code, string name) where TEnum : struct, Enum
    {
        if(!Enum.IsDefined(value))
        {
            throw new DomainException(code, $"{name} '{value}' is not defined.");
        }
        return value;
    }
    public static string? FindIntervalError(DateTimeOffset start, DateTimeOffset end)
    {
        string? timeError = FindUtcMinuteError(start) ?? FindUtcMinuteError(end);
        return timeError ?? (IsEmpty(start, end) ? ErrorCodes.IntervalEmpty : null);
    }
    public static DateTimeOffset UtcMinute(DateTimeOffset value, string name)
    {
        return FindUtcMinuteError(value) switch
        {
            null => value,
            ErrorCodes.TimeNotUtc => throw new DomainException(ErrorCodes.TimeNotUtc, $"{name} must be in UTC."),
            string code => throw new DomainException(code, $"{name} must be a whole minute."),
        };
    }
    public static DateTimeOffset IntervalEnd(DateTimeOffset start, DateTimeOffset end)
    {
        UtcMinute(end, nameof(end));
        if(IsEmpty(start, end))
        {
            throw new DomainException(ErrorCodes.IntervalEmpty, "Interval end must be after its start.");
        }
        return end;
    }
}