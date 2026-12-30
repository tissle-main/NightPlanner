using System.Globalization;
using NightPlanner.DataGen;

namespace NightPlanner.Api.Seeding;

/// <summary>Arguments of the seed command.</summary>
/// <param name="Options">Options of the generated data.</param>
/// <param name="Reset">Whether to replace the existing data.</param>
internal sealed record SeedArguments(GenerationOptions Options, bool Reset)
{
    #region Static
    /// <summary>Help on the arguments.</summary>
    public const string Usage = "seed [--scale small|medium] [--seed <number>] [--date yyyy-MM-dd] [--reset]";

    /// <summary>Reads the arguments, or returns null when they are wrong.</summary>
    /// <param name="args">Arguments from the command line.</param>
    /// <returns>The arguments, or null when they are wrong.</returns>
    public static SeedArguments? Parse(IReadOnlyList<string> args)
    {
        DataScale scale = DataScale.Small;
        ulong seed = GenerationOptions.DefaultSeed;
        DateOnly date = GenerationOptions.DefaultDate;
        bool reset = false;
        for(int i = 0; i < args.Count; i++)
        {
            string name = args[i];
            if(name == "--reset")
            {
                reset = true;
                continue;
            }
            i++;
            if(!TryRead(name, args.ElementAtOrDefault(i)))
            {
                return null;
            }
        }
        return new SeedArguments(new GenerationOptions(scale, seed, date), reset);

        bool TryRead(string name, string? value)
        {
            return name switch
            {
                //Enum.TryParse also accepts numbers, hence the second check.
                "--scale" => Enum.TryParse(value, ignoreCase: true, out scale) && Enum.IsDefined(scale),
                "--seed" => ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seed),
                "--date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date),
                _ => false,
            };
        }
    }
    #endregion
}