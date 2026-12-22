namespace NightPlanner.Api.Features.Programs;

internal sealed record ProgramPageResponse(IReadOnlyList<ProgramResponse> Items, int Page, int PageSize, int Total);