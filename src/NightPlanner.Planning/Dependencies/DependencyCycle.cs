namespace NightPlanner.Planning.Dependencies;

/// <summary>Search for a cycle in a dependency graph.</summary>
public static class DependencyCycle
{
    /// <summary>Returns the nodes of a cycle reachable from the roots, or null when there is none.</summary>
    /// <typeparam name="TNode">Type of the nodes of the graph.</typeparam>
    /// <param name="roots">Nodes to start the search from.</param>
    /// <param name="predecessorsOf">Returns the direct predecessors of a node.</param>
    /// <returns>The nodes of a cycle reachable from the roots, or null when there is none.</returns>
    public static IReadOnlyList<TNode>? Find<TNode>(IEnumerable<TNode> roots, Func<TNode, IReadOnlyList<TNode>> predecessorsOf) where TNode : notnull
    {
        //Depth-first search with an explicit stack: a chain of 100 000 blocks would overflow the call stack.
        //A node maps to its position on the current path, or to FinishedPosition once all its predecessors are explored.
        const int FinishedPosition = -1;
        Dictionary<TNode, int> positions = [];
        List<TNode> path = [];
        List<IReadOnlyList<TNode>> predecessors = [];
        List<int> nextPredecessors = [];
        foreach(TNode root in roots)
        {
            if(positions.ContainsKey(root))
            {
                continue;
            }
            Enter(root);
            while(path.Count > 0)
            {
                int next = nextPredecessors[^1];
                if(next == predecessors[^1].Count)
                {
                    Leave(path[^1]);
                    continue;
                }
                nextPredecessors[^1] = next + 1;
                TNode predecessor = predecessors[^1][next];
                if(!positions.TryGetValue(predecessor, out int position))
                {
                    Enter(predecessor);
                }
                else if(position != FinishedPosition)
                {
                    return ClosedPath(position);
                }
            }
        }
        return null;

        void Enter(TNode node)
        {
            positions.Add(node, path.Count);
            path.Add(node);
            predecessors.Add(predecessorsOf(node));
            nextPredecessors.Add(0);
        }

        void Leave(TNode node)
        {
            positions[node] = FinishedPosition;
            path.RemoveAt(path.Count - 1);
            predecessors.RemoveAt(predecessors.Count - 1);
            nextPredecessors.RemoveAt(nextPredecessors.Count - 1);
        }

        List<TNode> ClosedPath(int from)
        {
            List<TNode> cycle = path.GetRange(from, path.Count - from);
            cycle.Add(path[from]);
            return cycle;
        }
    }
}