namespace NightPlanner.Domain.Common;

/// <summary>Violation of a domain rule with a machine-readable code from <see cref="ErrorCodes"/>.</summary>
public sealed class DomainException(string code, string message, DomainErrorKind kind = DomainErrorKind.Validation) : Exception(message)
{
    public string Code { get; } = code;
    public DomainErrorKind Kind { get; } = kind;
}