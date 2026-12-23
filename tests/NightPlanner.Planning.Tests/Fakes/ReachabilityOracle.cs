namespace NightPlanner.Planning.Tests.Fakes;

internal static class ReachabilityOracle
{
    public static IReadOnlyList<int> DependentsOf(int root, int[][] predecessors)
    {
        //Warshall's transitive closure: unlike the search, it follows the dependencies from a block to its predecessors.
        int count = predecessors.Length;
        bool[,] dependsOn = new bool[count, count];
        for(int node = 0; node < count; node++)
        {
            foreach(int predecessor in predecessors[node])
            {
                dependsOn[node, predecessor] = true;
            }
        }
        for(int middle = 0; middle < count; middle++)
        {
            for(int from = 0; from < count; from++)
            {
                for(int to = 0; to < count; to++)
                {
                    dependsOn[from, to] |= dependsOn[from, middle] && dependsOn[middle, to];
                }
            }
        }
        return Enumerable.Range(0, count).Where(n => n != root && dependsOn[n, root]).ToList();
    }
}