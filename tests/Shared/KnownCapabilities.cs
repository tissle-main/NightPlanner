namespace NightPlanner.Tests.Shared;

/// <summary>Capability values from the examples in spec section 2, shared by unit and integration tests.</summary>
/// <remarks>The values are data of the observatory, not part of the domain, so they live in tests and not in NightPlanner.Domain.</remarks>
internal static class KnownCapabilities
{
    public const string Imaging = "imaging";
    public const string Spectroscopy = "spectroscopy";
    public const string FilterR = "filter:R";
    public const string Slit1Arcsec = "slit:1.0";
    public const string Slit2Arcsec = "slit:2.0";
}