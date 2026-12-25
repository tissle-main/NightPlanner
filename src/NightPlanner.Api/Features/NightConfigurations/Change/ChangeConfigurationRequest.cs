namespace NightPlanner.Api.Features.NightConfigurations.Change;

internal sealed record ChangeConfigurationRequest(IReadOnlyList<RequestedInstallation>? Installations);