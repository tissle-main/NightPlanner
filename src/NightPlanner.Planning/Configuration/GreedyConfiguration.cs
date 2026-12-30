namespace NightPlanner.Planning.Configuration;

/// <summary>Chooses a configuration by taking the most valuable pairs first.</summary>
/// <remarks>Serves as a baseline for the exact choice.</remarks>
public static class GreedyConfiguration
{
    /// <summary>Returns the installations chosen one by one in the order of decreasing value.</summary>
    /// <param name="telescopes">Telescopes with the number of their ports.</param>
    /// <param name="pairs">Compatible pairs of a telescope and an instrument with their values.</param>
    /// <returns>The installations chosen one by one in the order of decreasing value.</returns>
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