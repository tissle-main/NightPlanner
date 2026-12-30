namespace NightPlanner.Planning.Dependencies;

/// <summary>Search for everything that depends on a node.</summary>
public static class DependentSearch
{
    /// <summary>Returns all direct and indirect dependents of the node, each once and without the node itself.</summary>
    /// <typeparam name="TNode">Type of the nodes of the graph.</typeparam>
    /// <param name="root">Node whose dependents are looked for.</param>
    /// <param name="dependentsOf">Returns the direct dependents of a node.</param>
    /// <returns>All direct and indirect dependents of the node, each once and without the node itself.</returns>
    public static IReadOnlyList<TNode> Find<TNode>(TNode root, Func<TNode, IEnumerable<TNode>> dependentsOf) where TNode : notnull
    {
        //Breadth-first with the result as the queue: every node is expanded once, whatever the number of paths to it,
        //and a chain of 100 000 blocks does not grow the call stack.
        HashSet<TNode> visited = [root];
        List<TNode> found = dependentsOf(root).Where(visited.Add).ToList();
        for(int i = 0; i < found.Count; i++)
        {
            found.AddRange(dependentsOf(found[i]).Where(visited.Add));
        }
        return found;
    }
}