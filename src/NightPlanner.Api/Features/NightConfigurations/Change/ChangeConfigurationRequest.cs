namespace NightPlanner.Api.Features.NightConfigurations.Change;

/// <summary>New configuration of a night.</summary>
/// <param name="Installations">All the instruments to install; the others are removed.</param>
internal sealed record ChangeConfigurationRequest(IReadOnlyList<RequestedInstallation>? Installations);