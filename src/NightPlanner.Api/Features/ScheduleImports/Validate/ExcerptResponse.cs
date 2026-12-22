namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed record ExcerptResponse<T>(long Total, IReadOnlyList<T> Items);