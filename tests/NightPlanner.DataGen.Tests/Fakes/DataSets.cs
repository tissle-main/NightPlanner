namespace NightPlanner.DataGen.Tests.Fakes;

internal static class DataSets
{
    private static readonly Lazy<DataSet> SmallData = new(static DataSet() => Generate(DataScale.Small));
    private static readonly Lazy<DataSet> MediumData = new(static DataSet() => Generate(DataScale.Medium));

    public static DataSet Small
    {
        get => SmallData.Value;
    }
    public static DataSet Medium
    {
        get => MediumData.Value;
    }

    public static DataSet Get(DataScale scale)
    {
        return scale == DataScale.Small ? Small : Medium;
    }
    public static DataSet Generate(DataScale scale, ulong seed = GenerationOptions.DefaultSeed)
    {
        return DataGenerator.Generate(new GenerationOptions(scale, seed, GenerationOptions.DefaultDate));
    }
}