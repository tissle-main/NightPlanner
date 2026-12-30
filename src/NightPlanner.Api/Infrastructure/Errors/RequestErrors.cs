using System.Text.Json;
using FluentValidation.Results;

namespace NightPlanner.Api.Infrastructure.Errors;

/// <summary>Converts validation results to errors of a request.</summary>
internal static class RequestErrors
{
    /// <summary>A required field is missing.</summary>
    public const string FieldRequiredCode = "field_required";

    /// <summary>Converts the path of a property to the names used in JSON.</summary>
    /// <param name="propertyName">Path of the property in the validation result.</param>
    /// <returns>The path in the names of the JSON fields.</returns>
    private static string ToJsonPath(string propertyName)
    {
        return string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    /// <summary>Returns the errors of a validation result.</summary>
    /// <param name="validation">Result of the validation.</param>
    /// <returns>The errors of a validation result.</returns>
    public static IReadOnlyList<RequestError> From(ValidationResult validation)
    {
        return validation.Errors.Select(e => new RequestError(ToJsonPath(e.PropertyName), e.ErrorCode, e.ErrorMessage)).ToList();
    }
}