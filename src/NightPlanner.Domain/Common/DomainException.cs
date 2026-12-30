namespace NightPlanner.Domain.Common;

/// <summary>Violation of a domain rule with a machine-readable code.</summary>
/// <param name="code">Machine-readable code, one of <c>ErrorCodes</c>.</param>
/// <param name="message">Explanation for the user.</param>
/// <param name="kind">Nature of the error.</param>
public sealed class DomainException(string code, string message, DomainErrorKind kind = DomainErrorKind.Validation) : Exception(message)
{
    /// <summary>Machine-readable code, one of <c>ErrorCodes</c>.</summary>
    public string Code { get; } = code;

    /// <summary>Nature of the error.</summary>
    public DomainErrorKind Kind { get; } = kind;
}