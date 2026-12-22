namespace NightPlanner.Planning.Tests.Fakes;

internal static class KahnOracle
{
    public static bool HasCycle(int[][] predecessors)
    {
        int[] successorsLeft = new int[predecessors.Length];
        foreach(int predecessor in predecessors.SelectMany(p => p))
        {
            successorsLeft[predecessor]++;
        }
        Queue<int> ready = new(Enumerable.Range(0, predecessors.Length).Where(n => successorsLeft[n] == 0));
        int sorted = 0;
        while(ready.TryDequeue(out int node))
        {
            sorted++;
            foreach(int predecessor in predecessors[node])
            {
                if(--successorsLeft[predecessor] == 0)
                {
                    ready.Enqueue(predecessor);
                }
            }
        }
        return sorted < predecessors.Length;
    }
}