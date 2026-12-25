using System.Globalization;
using CsCheck;
using NightPlanner.Planning.Configuration;
using NightPlanner.Planning.Tests.Fakes;

namespace NightPlanner.Planning.Tests.Configuration;

public sealed class ConfigurationChoiceTests
{
    #region Static
    private static string Describe(IReadOnlyList<ConfigurationPair> pairs)
    {
        return string.Join(' ', pairs.Select(p => string.Create(CultureInfo.InvariantCulture, $"I{p.InstrumentId}@T{p.TelescopeId}")));
    }
    private static bool IsAllowed(
        IReadOnlyList<TelescopePorts> telescopes,
        IReadOnlyList<ConfigurationPair> all,
        IReadOnlyList<ConfigurationPair> chosen
    )
    {
        bool known = chosen.All(all.Contains);
        bool onceEach = chosen.Select(p => p.InstrumentId).Distinct().Count() == chosen.Count;
        return known && onceEach && telescopes.All(t => chosen.Count(p => p.TelescopeId == t.TelescopeId) <= t.Ports);
    }
    #endregion

    #region Instance
    [Test]
    public async Task Exact_FindsOptimum_OfExample9()
    {
        //Arrange
        TelescopePorts[] telescopes = [new(1, Ports: 1), new(2, Ports: 1)];
        ConfigurationPair[] pairs = [new(1, 1, 10), new(2, 1, 6), new(1, 2, 9)];

        //Act
        IReadOnlyList<ConfigurationPair> exact = ExactConfiguration.Choose(telescopes, pairs);
        IReadOnlyList<ConfigurationPair> greedy = GreedyConfiguration.Choose(telescopes, pairs);

        //Assert
        await Assert.That(Describe(exact)).IsEqualTo("I2@T1 I1@T2");
        await Assert.That(exact.Sum(p => p.ScoreMinutes)).IsEqualTo(15);
        await Assert.That(Describe(greedy)).IsEqualTo("I1@T1");
        await Assert.That(greedy.Sum(p => p.ScoreMinutes)).IsEqualTo(10);
    }

    [Test]
    public async Task Exact_UsesEveryPort_OfOneTelescope()
    {
        //Arrange
        TelescopePorts[] telescopes = [new(1, Ports: 2)];
        ConfigurationPair[] pairs = [new(1, 1, 5), new(1, 2, 7), new(1, 3, 6)];

        //Act
        IReadOnlyList<ConfigurationPair> exact = ExactConfiguration.Choose(telescopes, pairs);

        //Assert
        await Assert.That(Describe(exact)).IsEqualTo("I2@T1 I3@T1");
    }

    [Test]
    public async Task Exact_LeavesOutInstrumentsWithoutDemand()
    {
        //Arrange
        TelescopePorts[] telescopes = [new(1, Ports: 3), new(2, Ports: 1)];
        ConfigurationPair[] pairs = [new(1, 1, 0), new(1, 2, 3)];

        //Act
        IReadOnlyList<ConfigurationPair> exact = ExactConfiguration.Choose(telescopes, pairs);
        IReadOnlyList<ConfigurationPair> nothing = ExactConfiguration.Choose(telescopes, []);

        //Assert
        await Assert.That(Describe(exact)).IsEqualTo("I2@T1");
        await Assert.That(nothing).IsEmpty();
    }

    [Test]
    public void Exact_AgreesWithExhaustiveSearch()
    {
        //Act //Assert
        RandomConfigurations.Create(maxTelescopes: 3, maxInstruments: 6).Sample(c =>
        {
            IReadOnlyList<ConfigurationPair> exact = ExactConfiguration.Choose(c.Telescopes, c.Pairs);
            bool best = exact.Sum(p => p.ScoreMinutes) == ExhaustiveConfiguration.BestScoreMinutes(c.Telescopes, c.Pairs);
            return best && IsAllowed(c.Telescopes, c.Pairs, exact);
        }, iter: 20_000);
    }

    [Test]
    public void Greedy_IsAllowedAndNotBetterThanExact()
    {
        //Act //Assert
        RandomConfigurations.Create(maxTelescopes: 5, maxInstruments: 10).Sample(c =>
        {
            IReadOnlyList<ConfigurationPair> greedy = GreedyConfiguration.Choose(c.Telescopes, c.Pairs);
            long exact = ExactConfiguration.Choose(c.Telescopes, c.Pairs).Sum(p => p.ScoreMinutes);
            return IsAllowed(c.Telescopes, c.Pairs, greedy) && greedy.Sum(p => p.ScoreMinutes) <= exact;
        }, iter: 5_000);
    }

    [Test]
    public void Exact_DoesNotDependOnOrderOfData()
    {
        //Act //Assert
        RandomConfigurations.Create(maxTelescopes: 4, maxInstruments: 8).Sample(c =>
        {
            string direct = Describe(ExactConfiguration.Choose(c.Telescopes, c.Pairs));
            return direct == Describe(ExactConfiguration.Choose(c.Telescopes.Reverse().ToList(), c.Pairs.Reverse().ToList()));
        }, iter: 5_000);
    }
    #endregion
}