namespace NightPlanner.Planning.Dependencies;

public static class DependentSearch
{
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