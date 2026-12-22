using CsCheck;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Planning.Tests.Rules;

public sealed class StartWindowsTests
{
    #region Static
    private const int Horizon = 40;

    private static readonly Gen<StartRange> Range = Gen.Select(
        gen1: Gen.Int[0, Horizon - 1],
        gen2: Gen.Int[0, Horizon - 1],
        selector: static StartRange(int first, int last) =>
        {
            return new StartRange(first, last);
        }
    );

    private static HashSet<int> Minutes(IEnumerable<StartRange> ranges)
    {
        return Enumerable.Range(0, Horizon).Where(m => ranges.Any(r => r.Contains(m))).ToHashSet();
    }
    private static bool IsNormalized(StartWindows windows)
    {
        bool filled = windows.Ranges.All(r => r.First <= r.Last);
        return filled && windows.Ranges.Zip(windows.Ranges.Skip(1)).All(p => p.First.Last < p.Second.First);
    }
    #endregion

    #region Instance
    [Test]
    public void Operations_AgreeWithSetsOfMinutes()
    {
        //Arrange
        Gen<(StartRange[] Left, StartRange[] Right, StartRange Range)> cases = Gen.Select(Range.Array[0, 5], Range.Array[0, 5], Range);

        //Act //Assert
        cases.Sample(c =>
        {
            StartWindows left = StartWindows.Of(c.Left);
            StartWindows common = left.Intersect(StartWindows.Of(c.Right));
            StartWindows within = left.Within(c.Range.First, c.Range.Last);
            StartWindows except = c.Range.First <= c.Range.Last ? left.Except(c.Range) : left;

            HashSet<int> minutes = Minutes(c.Left);
            HashSet<int> inRange = Minutes([c.Range]);
            StartWindows[] results = [left, common, within, except];
            bool normalized = results.All(IsNormalized);
            bool sameLeft = Minutes(left.Ranges).SetEquals(minutes);
            bool sameCommon = Minutes(common.Ranges).SetEquals(minutes.Intersect(Minutes(c.Right)));
            bool sameWithin = Minutes(within.Ranges).SetEquals(minutes.Intersect(inRange));
            bool sameExcept = Minutes(except.Ranges).SetEquals(minutes.Except(inRange));
            return normalized && sameLeft && sameCommon && sameWithin && sameExcept;
        }, iter: 10_000);
    }
    #endregion
}