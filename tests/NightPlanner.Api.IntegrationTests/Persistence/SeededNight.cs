namespace NightPlanner.Api.IntegrationTests.Persistence;

internal sealed record SeededNight(
    int SiteId,
    int TelescopeId,
    int InstrumentId,
    int NightId,
    int TargetId,
    int ProgramId,
    int PredecessorId
);