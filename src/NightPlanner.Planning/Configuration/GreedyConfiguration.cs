namespace NightPlanner.Planning.Configuration;

public static class GreedyConfiguration
{
    public static IReadOnlyList<ConfigurationPair> Choose(IReadOnlyList<TelescopePorts> telescopes, IReadOnlyList<ConfigurationPair> pairs)
    {
        //Only for the comparison with the exact choice.
        Dictionary<int, int> freePorts = telescopes.ToDictionary(t => t.TelescopeId, t => t.Ports);
        HashSet<int> installed = [];
        List<ConfigurationPair> chosen = [];
        IOrderedEnumerable<ConfigurationPair> byValue = pairs.Where(p => p.ScoreMinutes > 0).OrderByDescending(p => p.ScoreMinutes);
        IOrderedEnumerable<ConfigurationPair> ordered = byValue.ThenBy(p => p.TelescopeId).ThenBy(p => p.InstrumentId);
        foreach(ConfigurationPair pair in ordered)
        {
            if(!TryMarkInstalled(pair))
            {
                continue;
            }
            freePorts[pair.TelescopeId]--;
            chosen.Add(pair);
        }
        return chosen.OrderBy(p => p.TelescopeId).ThenBy(p => p.InstrumentId).ToList();

        bool TryMarkInstalled(ConfigurationPair pair)
        {
            return freePorts[pair.TelescopeId] > 0 && installed.Add(pair.InstrumentId);
        }
    }
}