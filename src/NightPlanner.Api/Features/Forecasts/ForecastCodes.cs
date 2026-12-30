namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Error codes of forecasts.</summary>
internal static class ForecastCodes
{
    /// <summary>The number of nights is out of range.</summary>
    public const string NightsInvalid = "forecast_nights_invalid";

    /// <summary>The first night is not acceptable.</summary>
    public const string FromInvalid = "forecast_from_invalid";

    /// <summary>There are no nights to forecast.</summary>
    public const string HorizonEmpty = "forecast_horizon_empty";
}