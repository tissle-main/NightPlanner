using CsCheck;
using NightPlanner.Planning.Dependencies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Dependencies;

public sealed class DependencyCycleTests
{
    #region Static
    private const int LongChainLength = 100_000;

    private static string Find(Dictionary<string, string[]> graph, params string[] roots)
    {
        IReadOnlyList<string>? cycle = DependencyCycle.Find(roots, node => graph.GetValueOrDefault(node) ?? []);
        return string.Join(',', cycle ?? []);
    }
    private static IReadOnlyList<int>? FindInChain(bool closed)
    {
        //Block i depends on block i - 1; the search starts from the last block, so it goes through the whole chain.
        return DependencyCycle.Find(Enumerable.Range(0, LongChainLength).Reverse(), PredecessorsOf);

        IReadOnlyList<int> PredecessorsOf(int node)
        {
            if(node > 0)
            {
                return [node - 1];
            }
            return closed ? [LongChainLength - 1] : [];
        }
    }
    private static bool IsCycle(IReadOnlyList<int> cycle, int[][] predecessors)
    {
        bool closed = cycle.Count > 1 && cycle[0] == cycle[^1];
        bool followsPredecessors = cycle.Zip(cycle.Skip(1)).All(p => predecessors[p.First].Contains(p.Second));
        bool simple = cycle.Skip(1).Distinct().Count() == cycle.Count - 1;
        return closed && followsPredecessors && simple;
    }
    #endregion

    #region Instance
    [Test]
    public async Task Find_ReturnsClosedPath_ForSpecificationExample()
    {
        //Arrange
        Dictionary<string, string[]> graph = new()
        {
            ["X"] = ["Z"],
            ["Y"] = ["X"],
            ["Z"] = ["Y"],
        };

        //Act
        string cycle = Find(graph, "X", "Y", "Z");

        //Assert
        await Assert.That(cycle).IsEqualTo("X,Z,Y,X");
    }

    [Test]
    public async Task Find_ReturnsCycle_WhenBlockDependsOnItself()
    {
        //Arrange
        Dictionary<string, string[]> graph = new()
        {
            ["X"] = ["X"],
        };

        //Act
        string cycle = Find(graph, "X");

        //Assert
        await Assert.That(cycle).IsEqualTo("X,X");
    }

    [Test]
    public async Task Find_ReturnsCycle_ForTwoBlocks()
    {
        //Arrange
        Dictionary<string, string[]> graph = new()
        {
            ["A"] = ["B"],
            ["B"] = ["A"],
        };

        //Act
        string cycle = Find(graph, "A");

        //Assert
        await Assert.That(cycle).IsEqualTo("A,B,A");
    }

    [Test]
    public async Task Find_ExcludesPathThatLeadsToCycle()
    {
        //Arrange
        Dictionary<string, string[]> graph = new()
        {
            ["start"] = ["A"],
            ["A"] = ["B"],
            ["B"] = ["A"],
        };

        //Act
        string cycle = Find(graph, "start");

        //Assert
        await Assert.That(cycle).IsEqualTo("A,B,A");
    }

    [Test]
    public async Task Find_ReturnsNull_ForDiamond()
    {
        //Arrange
        Dictionary<string, string[]> graph = new()
        {
            ["D"] = ["B", "C"],
            ["B"] = ["A"],
            ["C"] = ["A"],
        };

        //Act
        string cycle = Find(graph, "D", "C", "B", "A");

        //Assert
        await Assert.That(cycle).IsEmpty();
    }

    [Test]
    public async Task Find_ReturnsNull_ForLongChain()
    {
        //Act
        IReadOnlyList<int>? cycle = FindInChain(closed: false);

        //Assert
        await Assert.That(cycle).IsNull();
    }

    [Test]
    public async Task Find_ReturnsWholeChain_WhenLongChainIsClosed()
    {
        //Act
        IReadOnlyList<int>? cycle = FindInChain(closed: true);

        //Assert
        await Assert.That(cycle).IsNotNull();
        await Assert.That(cycle!.Count).IsEqualTo(LongChainLength + 1);
    }

    [Test]
    public void Find_AgreesWithTopologicalSort_OnRandomGraphs()
    {
        //Arrange
        Gen<int[][]> graphs = Gen.Int[1, 12].SelectMany(n => Gen.Int[0, n - 1].Array[0, 3].Array[n]);

        //Act //Assert
        graphs.Sample(predecessors =>
        {
            IReadOnlyList<int>? cycle = DependencyCycle.Find(Enumerable.Range(0, predecessors.Length), node => predecessors[node]);
            if(cycle is null)
            {
                return !KahnOracle.HasCycle(predecessors);
            }
            return KahnOracle.HasCycle(predecessors) && IsCycle(cycle, predecessors);
        }, iter: 10_000);
    }
    #endregion
}