using System.Text.Json;
using FluentValidation.Results;

namespace NightPlanner.Api.Infrastructure.Errors;

internal static class RequestErrors
{
    public const string FieldRequiredCode = "field_required";

    private static string ToJsonPath(string propertyName)
    {
        return string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
    public static IReadOnlyList<RequestError> From(ValidationResult validation)
    {
        return validation.Errors.Select(e => new RequestError(ToJsonPath(e.PropertyName), e.ErrorCode, e.ErrorMessage)).ToList();
    }
}