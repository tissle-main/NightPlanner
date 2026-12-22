namespace NightPlanner.Planning.Dependencies;

public static class DependencyCycle
{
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