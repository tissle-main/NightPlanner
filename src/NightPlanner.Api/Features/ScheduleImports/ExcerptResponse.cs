namespace NightPlanner.Api.Features.ScheduleImports;

internal sealed record ExcerptResponse<T>(long Total, IReadOnlyList<T> Items);