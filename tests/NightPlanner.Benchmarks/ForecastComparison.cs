using System.Diagnostics;
using System.Globalization;
using NightPlanner.Planning.Forecasting;
using NightPlanner.Planning.Strategies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Benchmarks;

internal static class ForecastComparison
{
    private const int HorizonNights = 30;

    private static decimal DeviationOf(ProgramForecast program)
    {
        return program.TargetShare is decimal target ? Math.Abs(target - program.ActualShare!.Value) : 0m;
    }
    private static void PrintForecast(TextWriter output, int firstNight, string strategy, bool fairness)
    {
        ForecastInput input = MediumNight.Horizon(firstNight, HorizonNights, fairness, strategy);
        Stopwatch elapsed = Stopwatch.StartNew();
        HorizonForecaster forecaster = new(input);
        int planned = forecaster.Run(CancellationToken.None).Sum(n => n.Added.Count);
        ForecastSummary summary = forecaster.Summarize();
        elapsed.Stop();
        ProgramForecast farthest = summary.Programs.MaxBy(DeviationOf)!;
        int remaining = input.Nights[0].Snapshot.Programs.Single(p => p.Id == farthest.ProgramId).RemainingMinutes;
        decimal meanDeviation = summary.Programs.Average(DeviationOf);
        decimal? largestTarget = summary.Programs.Max(p => p.TargetShare);
        string values = string.Create(CultureInfo.InvariantCulture, $"{summary.PlanValue:F1} | {summary.MaxShareDeviation:F4} | {meanDeviation:F4}");
        string programs = string.Create(CultureInfo.InvariantCulture, $"{farthest.ProgramId} ({remaining} min left) | {largestTarget:F4}");
        string counts = string.Create(CultureInfo.InvariantCulture, $"{planned} | {summary.AtRisk.Count} | {elapsed.Elapsed.TotalSeconds:F1}");
        string result = $"{values} | {programs} | {counts}";
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| +{firstNight} | {strategy} | {(fairness ? "yes" : "no")} | {result} |"));
    }
    public static void Print(TextWriter output)
    {
        output.WriteLine("| First night | Strategy | Fairness | PlanValue | MaxShareDeviation | Mean deviation | Farthest program |"
            + " Largest target | Planned | At risk | Seconds |");

        output.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|");
        int[] firstNights = [0, 30];
        foreach(int firstNight in firstNights)
        {
            foreach(string strategy in PlanningStrategies.Names)
            {
                PrintForecast(output, firstNight, strategy, fairness: false);
                PrintForecast(output, firstNight, strategy, fairness: true);
            }
        }
    }
}