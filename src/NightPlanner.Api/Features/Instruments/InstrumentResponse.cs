namespace NightPlanner.Api.Features.Instruments;

internal sealed record InstrumentResponse(int Id, int SiteId, string Name, IReadOnlyList<string> Capabilities, IReadOnlyList<int> TelescopeIds);