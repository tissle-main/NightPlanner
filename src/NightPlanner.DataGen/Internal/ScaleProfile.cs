namespace NightPlanner.DataGen.Internal;

internal sealed record ScaleProfile(
    IReadOnlyList<SiteProfile> Sites,
    IReadOnlyList<int> TelescopesPerSite,
    int InstrumentsPerSite,
    int Targets,
    int Programs,
    int PrincipalInvestigators,
    int ObservationBlocks,
    int Series,
    int Nights,
    int PastNights,
    int PublishedPlanNights
)
{
    #region Static
    private static readonly SiteProfile[] Consortium =
    [
        new("Roque de los Muchachos", "Atlantic/Canary", NightStartMinute: 20 * 60, NightMinutes: 600, Latitude: 29),
        new("Paranal", "America/Santiago", NightStartMinute: 23 * 60 + 30, NightMinutes: 600, Latitude: -25),
        new("Mauna Kea", "Pacific/Honolulu", NightStartMinute: 29 * 60, NightMinutes: 600, Latitude: 20),
    ];

    public static ScaleProfile For(DataScale scale)
    {
        return scale switch
        {
            DataScale.Small => new ScaleProfile(
                Sites: [Consortium[0]],
                TelescopesPerSite: [2],
                InstrumentsPerSite: 4,
                Targets: 40,
                Programs: 5,
                PrincipalInvestigators: 3,
                ObservationBlocks: 60,
                Series: 2,
                Nights: 7,
                PastNights: 0,
                PublishedPlanNights: 0
            ),
            DataScale.Medium => new ScaleProfile(
                Sites: Consortium,
                TelescopesPerSite: [3, 3, 2],
                InstrumentsPerSite: 4,
                Targets: 3000,
                Programs: 60,
                PrincipalInvestigators: 20,
                ObservationBlocks: 20_000,
                Series: 60,
                Nights: 90,
                PastNights: 11,
                PublishedPlanNights: 30
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "Unknown data scale."),
        };
    }
    #endregion
}