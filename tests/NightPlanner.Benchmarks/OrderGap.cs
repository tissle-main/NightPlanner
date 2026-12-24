namespace NightPlanner.Benchmarks;

internal sealed record OrderGap(int Assignments, int Before, int Reordered, int Smallest)
{
    public int Minutes
    {
        get => Reordered - Smallest;
    }
}