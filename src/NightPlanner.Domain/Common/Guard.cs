using System.Globalization;
using System.Numerics;

namespace NightPlanner.Domain.Common;

/// <summary>Argument checks shared by the domain types; each returns the accepted value or throws a <c>DomainException</c>.</summary>
internal static class Guard
{
    /// <summary>Returns the error code when the time is not a whole UTC minute, otherwise null.</summary>
    /// <param name="value">Value to check.</param>
    /// <returns>Code of the error, or null when the time is valid.</returns>
    private static string? FindUtcMinuteError(DateTimeOffset value)
    {
        if(value.Offset != TimeSpan.Zero)
        {
            return ErrorCodes.TimeNotUtc;
        }
        return value.Ticks % TimeSpan.TicksPerMinute != 0 ? ErrorCodes.TimeNotWholeMinute : null;
    }

    /// <summary>Tells whether the interval contains no time.</summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval, exclusive.</param>
    /// <returns><c>true</c> if the end is not after the start; otherwise, <c>false</c>.</returns>
    private static bool IsEmpty(DateTimeOffset start, DateTimeOffset end)
    {
        return end <= start;
    }

    /// <summary>Requires a non-blank text and returns it trimmed.</summary>
    /// <param name="value">Value to check.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The text without spaces at its ends.</returns>
    /// <exception cref="DomainException">The text is blank.</exception>
    public static string NotBlank(string value, string code, string name)
    {
        if(string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, $"{name} is required.");
        }
        return value.Trim();
    }

    /// <summary>Requires a non-blank text of limited length and returns it trimmed.</summary>
    /// <param name="value">Value to check.</param>
    /// <param name="maxLength">Largest allowed length, in characters.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The text without spaces at its ends.</returns>
    /// <exception cref="DomainException">The text is blank or too long.</exception>
    public static string Text(string value, int maxLength, string code, string name)
    {
        string trimmed = NotBlank(value, code, name);
        if(trimmed.Length > maxLength)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be at most {maxLength} characters long."));
        }
        return trimmed;
    }

    /// <summary>Requires a value between the bounds, both inclusive.</summary>
    /// <typeparam name="T">Type of the value.</typeparam>
    /// <param name="value">Value to check.</param>
    /// <param name="min">Smallest allowed value, inclusive.</param>
    /// <param name="max">Largest allowed value, inclusive.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The value is outside the bounds.</exception>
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

    /// <summary>Requires a value not less than the minimum.</summary>
    /// <typeparam name="T">Type of the value.</typeparam>
    /// <param name="value">Value to check.</param>
    /// <param name="min">Smallest allowed value, inclusive.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The value is less than the minimum.</exception>
    public static T AtLeast<T>(T value, T min, string code, string name) where T : INumber<T>
    {
        if(value < min)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be at least {min}, but was {value}."));
        }
        return value;
    }

    /// <summary>Requires a value greater than zero.</summary>
    /// <typeparam name="T">Numeric type of the value.</typeparam>
    /// <param name="value">Value to check.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The value is not positive.</exception>
    public static T Positive<T>(T value, string code, string name) where T : INumber<T>
    {
        if(value <= T.Zero)
        {
            throw new DomainException(code, string.Create(CultureInfo.InvariantCulture, $"{name} must be positive, but was {value}."));
        }
        return value;
    }

    /// <summary>Requires a declared member of the enumeration.</summary>
    /// <typeparam name="TEnum">Enumeration of the value.</typeparam>
    /// <param name="value">Value to check.</param>
    /// <param name="code">Code of the error to throw when the value is not valid.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The value is not a member of the enumeration.</exception>
    public static TEnum Defined<TEnum>(TEnum value, string code, string name) where TEnum : struct, Enum
    {
        if(!Enum.IsDefined(value))
        {
            throw new DomainException(code, $"{name} '{value}' is not defined.");
        }
        return value;
    }

    /// <summary>Returns the code of the first error in the bounds of an interval, or null when they are valid.</summary>
    /// <param name="start">Start of the interval, UTC.</param>
    /// <param name="end">End of the interval, UTC, exclusive.</param>
    /// <returns>Code of the first error, or null when the bounds are valid.</returns>
    public static string? FindIntervalError(DateTimeOffset start, DateTimeOffset end)
    {
        string? timeError = FindUtcMinuteError(start) ?? FindUtcMinuteError(end);
        return timeError ?? (IsEmpty(start, end) ? ErrorCodes.IntervalEmpty : null);
    }

    /// <summary>Requires a whole UTC minute.</summary>
    /// <param name="value">Value to check.</param>
    /// <param name="name">Name of the value for the error message.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The time is not in UTC or is not a whole minute.</exception>
    public static DateTimeOffset UtcMinute(DateTimeOffset value, string name)
    {
        return FindUtcMinuteError(value) switch
        {
            null => value,
            ErrorCodes.TimeNotUtc => throw new DomainException(ErrorCodes.TimeNotUtc, $"{name} must be in UTC."),
            string code => throw new DomainException(code, $"{name} must be a whole minute."),
        };
    }

    /// <summary>Requires an end that is a whole UTC minute after the start.</summary>
    /// <param name="start">Start of the interval, UTC.</param>
    /// <param name="end">End of the interval, UTC, exclusive.</param>
    /// <returns>The checked value.</returns>
    /// <exception cref="DomainException">The end is not a whole UTC minute or is not after the start.</exception>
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