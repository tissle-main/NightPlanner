using CsCheck;
using NightPlanner.Planning.Configuration;

namespace NightPlanner.Planning.Tests.Fakes;

internal static class RandomConfigurations
{
    private const int MaxValue = 12;

    public static Gen<(TelescopePorts[] Telescopes, ConfigurationPair[] Pairs)> Create(int maxTelescopes, int maxInstruments)
    {
        //Small values, so that equal ones are frequent. A negative value means that the pair is incompatible.
        return Gen.Select(Gen.Int[1, 3].Array[1, maxTelescopes], Gen.Int[0, maxInstruments]).SelectMany(sizes =>
        {
            (int[] ports, int instruments) = sizes;
            TelescopePorts[] telescopes = ports.Index().Select(p => new TelescopePorts(p.Index + 1, p.Item)).ToArray();
            return Gen.Int[-4, MaxValue].Array[ports.Length * instruments].Select(values =>
            {
                IEnumerable<ConfigurationPair> pairs = values.Index().Where(v => v.Item >= 0).Select(
                    v => new ConfigurationPair(v.Index % ports.Length + 1, v.Index / ports.Length + 1, v.Item)
                );
                return (telescopes, pairs.ToArray());
            });
        });
    }
}