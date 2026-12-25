using NightPlanner.Planning.Configuration;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class ExhaustiveConfiguration
{
    public static long BestScoreMinutes(IReadOnlyList<TelescopePorts> telescopes, IReadOnlyList<ConfigurationPair> pairs)
    {
        List<int> instrumentIds = pairs.Select(p => p.InstrumentId).Distinct().ToList();
        Dictionary<int, int> freePorts = telescopes.ToDictionary(t => t.TelescopeId, t => t.Ports);
        return BestFrom(0);

        long BestFrom(int index)
        {
            if(index == instrumentIds.Count)
            {
                return 0;
            }
            long best = BestFrom(index + 1);
            foreach(ConfigurationPair pair in pairs.Where(p => p.InstrumentId == instrumentIds[index] && freePorts[p.TelescopeId] > 0))
            {
                freePorts[pair.TelescopeId]--;
                best = Math.Max(best, pair.ScoreMinutes + BestFrom(index + 1));
                freePorts[pair.TelescopeId]++;
            }
            return best;
        }
    }
}