using CsCheck;
using NightPlanner.Planning.Dependencies;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Dependencies;

public sealed class DependentSearchTests
{
    #region Static
    private const int LongChainLength = 100_000;

    private static IReadOnlyList<int> Find(int root, params (int Dependent, int Predecessor)[] dependencies)
    {
        ILookup<int, int> dependents = dependencies.ToLookup(d => d.Predecessor, d => d.Dependent);
        return DependentSearch.Find(root, id => dependents[id]);
    }
    #endregion

    #region Instance
    [Test]
    public async Task Find_ReturnsEachDependentOnce_ForSpecificationExample()
    {
        //Arrange: blocks 2 and 3 depend on 1, block 4 on 2 and 3; block 5 is independent.
        (int, int)[] dependencies = [(2, 1), (3, 1), (4, 2), (4, 3)];

        //Act
        IReadOnlyList<int> dependents = Find(1, dependencies);

        //Assert
        await Assert.That(string.Join(',', dependents.Order())).IsEqualTo("2,3,4");
    }

    [Test]
    public async Task Find_IgnoresPredecessorsAndSiblings()
    {
        //Act
        IReadOnlyList<int> dependents = Find(2, (2, 1), (3, 1), (4, 2));

        //Assert
        await Assert.That(string.Join(',', dependents)).IsEqualTo("4");
    }

    [Test]
    public async Task Find_ReturnsNothing_WhenNoBlockDependsOnRoot()
    {
        //Act
        IReadOnlyList<int> dependents = Find(4, (4, 2), (2, 1));

        //Assert
        await Assert.That(dependents).IsEmpty();
    }

    [Test]
    public async Task Find_ReturnsWholeChain_WhenItIsLong()
    {
        //Act
        IReadOnlyList<int> dependents = DependentSearch.Find<int>(0, id => id < LongChainLength ? [id + 1] : []);

        //Assert
        await Assert.That(dependents.Count).IsEqualTo(LongChainLength);
        await Assert.That(dependents[^1]).IsEqualTo(LongChainLength);
    }

    [Test]
    public async Task Find_ExpandsEveryBlockOnce_InChainOfDiamonds()
    {
        //Arrange: diamonds 0 -> (1, 2) -> 3 -> (4, 5) -> 6 and so on have 2^60 paths from the first block to the last one.
        const int Diamonds = 60;
        List<(int, int)> dependencies = [];
        for(int top = 0; top < 3 * Diamonds; top += 3)
        {
            dependencies.AddRange([(top + 1, top), (top + 2, top), (top + 3, top + 1), (top + 3, top + 2)]);
        }

        //Act
        IReadOnlyList<int> dependents = Find(0, dependencies.ToArray());

        //Assert
        await Assert.That(dependents.Count).IsEqualTo(3 * Diamonds);
    }

    [Test]
    public void Find_AgreesWithTransitiveClosure_OnRandomGraphs()
    {
        //Arrange
        Gen<int[][]> graphs = Gen.Int[1, 12].SelectMany(n => Gen.Int[0, n - 1].Array[0, 3].Array[n]);

        //Act //Assert
        graphs.Sample(predecessors =>
        {
            IEnumerable<(int Node, int Predecessor)> edges = Enumerable.Range(0, predecessors.Length).SelectMany(
                collectionSelector: node => predecessors[node],
                resultSelector: static (int Node, int Predecessor)(int node, int predecessor) =>
                {
                    return (node, predecessor);
                }
            );
            ILookup<int, int> dependents = edges.ToLookup(e => e.Predecessor, e => e.Node);
            return Enumerable.Range(0, predecessors.Length).All(root =>
            {
                IEnumerable<int> found = DependentSearch.Find(root, id => dependents[id]).Order();
                return found.SequenceEqual(ReachabilityOracle.DependentsOf(root, predecessors));
            });
        }, iter: 10_000);
    }
    #endregion
}