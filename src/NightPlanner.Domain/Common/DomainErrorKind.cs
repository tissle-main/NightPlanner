namespace NightPlanner.Domain.Common;

/// <summary>Nature of a domain error; determines how it is reported to the caller.</summary>
public enum DomainErrorKind
{
    /// <summary>The input breaks a rule regardless of the current state.</summary>
    Validation,

    /// <summary>The request is valid but not possible in the current state.</summary>
    Conflict,

    /// <summary>The requested item does not exist.</summary>
    NotFound,
}