namespace NightPlanner.Domain.Common;

/// <summary>What kind of rule a <see cref="DomainException"/> reports.</summary>
/// <remarks>The domain states the meaning of a violation; the API maps it to an HTTP status.</remarks>
public enum DomainErrorKind
{
    /// <summary>The values are invalid regardless of the current state.</summary>
    Validation,
    /// <summary>The values are valid, but the operation conflicts with the current state.</summary>
    Conflict,
    /// <summary>An entity the operation refers to does not exist inside the aggregate.</summary>
    NotFound,
}