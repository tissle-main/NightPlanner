namespace NightPlanner.DataGen.Internal;

/// <summary>Amounts of data for a scale.</summary>
/// <param name="Sites">Profiles of the sites.</param>
/// <param name="TelescopesPerSite">Number of telescopes at each site.</param>
/// <param name="InstrumentsPerSite">Number of instruments at every site.</param>
/// <param name="Targets">Number of targets.</param>
/// <param name="Programs">Number of programs.</param>
/// <param name="PrincipalInvestigators">Number of principal investigators.</param>
/// <param name="ObservationBlocks">Number of separate blocks.</param>
/// <param name="Series">Number of series.</param>
/// <param name="Nights">Number of nights at every site.</param>
/// <param name="PastNights">How many of the nights start before the current date.</param>
/// <param name="PublishedPlanNights">How many of the upcoming nights have a published plan.</param>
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
    /// <summary>Profiles of all the sites.</summary>
    private static readonly SiteProfile[] Consortium =
    [
        new("Roque de los Muchachos", "Atlantic/Canary", NightStartMinute: 20 * 60, NightMinutes: 600, Latitude: 29),
        new("Paranal", "America/Santiago", NightStartMinute: 23 * 60 + 30, NightMinutes: 600, Latitude: -25),
        new("Mauna Kea", "Pacific/Honolulu", NightStartMinute: 29 * 60, NightMinutes: 600, Latitude: 20),
    ];

    /// <summary>Returns the profile of the scale.</summary>
    /// <param name="scale">Scale of the data.</param>
    /// <returns>The profile of the scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scale is unknown.</exception>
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