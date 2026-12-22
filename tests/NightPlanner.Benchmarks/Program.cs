using BenchmarkDotNet.Running;
using NightPlanner.Benchmarks;

if(args is ["compare"])
{
    StrategyComparison.Print(Console.Out);
    return;
}
BenchmarkSwitcher.FromAssembly(typeof(PlanningBenchmarks).Assembly).Run(args);