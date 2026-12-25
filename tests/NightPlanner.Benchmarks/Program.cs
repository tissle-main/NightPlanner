using BenchmarkDotNet.Running;
using NightPlanner.Benchmarks;

if(args is ["compare"])
{
    StrategyComparison.Print(Console.Out);
    return;
}
if(args is ["compare-order"])
{
    OrderComparison.Print(Console.Out);
    return;
}
if(args is ["compare-forecast"])
{
    ForecastComparison.Print(Console.Out);
    return;
}
if(args is ["compare-configuration"])
{
    ConfigurationComparison.Print(Console.Out);
    return;
}
if(args is ["compare-consortium"])
{
    await ConsortiumComparison.PrintAsync(Console.Out);
    return;
}
if(args is ["generate-import", string path, string schedule])
{
    await ImportFile.WriteAsync(path, schedule);
    return;
}
BenchmarkSwitcher.FromAssembly(typeof(PlanningBenchmarks).Assembly).Run(args);