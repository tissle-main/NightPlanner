namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal sealed record NewDependency(string? ClientKey, int? ObservationBlockId, int LagMinutes);