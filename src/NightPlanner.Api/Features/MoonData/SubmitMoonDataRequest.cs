namespace NightPlanner.Api.Features.MoonData;

internal sealed record SubmitMoonDataRequest(IReadOnlyList<MoonDataHour?>? Hours)
{
    #region Static
    public const int MaxHours = 744;
    #endregion
}