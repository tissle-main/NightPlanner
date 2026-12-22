using NightPlanner.Planning.Dependencies;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

internal static class BatchCycle
{
    public static IReadOnlyList<string>? Find(IReadOnlyList<NewObservationBlock> items)
    {
        //Only the edges between new blocks can close a cycle: existing blocks cannot depend on blocks that do not exist yet.
        Dictionary<string, int> indexByKey = new(StringComparer.Ordinal);
        for(int i = 0; i < items.Count; i++)
        {
            if(items[i].ClientKey is string key)
            {
                indexByKey.Add(key, i);
            }
        }
        int[][] predecessors = items.Select(PredecessorIndexes).ToArray();
        IReadOnlyList<int>? cycle = DependencyCycle.Find(Enumerable.Range(0, items.Count), i => predecessors[i]);
        return cycle?.Select(i => items[i].ClientKey!).ToList();

        int[] PredecessorIndexes(NewObservationBlock item)
        {
            IEnumerable<NewDependency> dependencies = item.Dependencies ?? [];
            return dependencies.Where(d => d.ClientKey is not null).Select(d => indexByKey[d.ClientKey!]).ToArray();
        }
    }
}