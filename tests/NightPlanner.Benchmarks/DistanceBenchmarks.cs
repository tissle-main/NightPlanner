using BenchmarkDotNet.Attributes;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Benchmarks;

[MemoryDiagnoser]
public class DistanceBenchmarks
{
    #region Static
    private const int Targets = 3_000;
    private const int Planned = 60;

    private static double ForEachPair(Func<int, int, double> distance)
    {
        //As in a fill of the night: every candidate target against the targets that are already planned.
        double sum = 0;
        for(int from = 0; from < Targets; from++)
        {
            for(int to = 0; to < Planned; to++)
            {
                sum += distance(from, to * (Targets / Planned));
            }
        }
        return sum;
    }
    #endregion

    #region Instance
    private readonly double[] rightAscensions = new double[Targets];
    private readonly double[] declinations = new double[Targets];
    private readonly SkyDirection[] directions = new SkyDirection[Targets];
    private readonly Dictionary<(int From, int To), double> pairs = [];

    [GlobalSetup]
    public void Setup()
    {
        for(int i = 0; i < Targets; i++)
        {
            this.rightAscensions[i] = i * 137.508 % 360;
            this.declinations[i] = i * 77.77 % 100 - 50;
            this.directions[i] = new SkyDirection(this.rightAscensions[i], this.declinations[i]);
        }
        ForEachPair(
            distance: double(int from, int to) =>
            {
                this.pairs[(from, to)] = this.directions[from].DegreesTo(this.directions[to]);
                return 0;
            }
        );
    }

    [Benchmark]
    public double UnitVectors()
    {
        return ForEachPair(
            distance: double(int from, int to) =>
            {
                return this.directions[from].DegreesTo(this.directions[to]);
            }
        );
    }

    [Benchmark]
    public double CachedPairs()
    {
        return ForEachPair(
            distance: double(int from, int to) =>
            {
                return this.pairs[(from, to)];
            }
        );
    }

    [Benchmark]
    public double FromCoordinates()
    {
        return ForEachPair(
            distance: double(int from, int to) =>
            {
                SkyDirection first = new(this.rightAscensions[from], this.declinations[from]);
                return first.DegreesTo(new SkyDirection(this.rightAscensions[to], this.declinations[to]));
            }
        );
    }
    #endregion
}