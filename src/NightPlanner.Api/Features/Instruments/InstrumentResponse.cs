namespace NightPlanner.Api.Features.Instruments;

/// <summary>Instrument in a response.</summary>
/// <param name="Id">Identifier of the instrument.</param>
/// <param name="SiteId">Site of the instrument.</param>
/// <param name="Name">Name of the instrument.</param>
/// <param name="Capabilities">What the instrument can do.</param>
/// <param name="TelescopeIds">Telescopes on which it can be installed.</param>
internal sealed record InstrumentResponse(int Id, int SiteId, string Name, IReadOnlyList<string> Capabilities, IReadOnlyList<int> TelescopeIds);