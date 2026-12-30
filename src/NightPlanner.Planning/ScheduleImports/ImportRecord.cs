namespace NightPlanner.Planning.ScheduleImports;

/// <summary>Record of a file before any checks.</summary>
/// <param name="Index">Zero-based position in the file.</param>
/// <param name="BlockId">Observed block, if given.</param>
/// <param name="TelescopeId">Telescope, if given.</param>
/// <param name="InstrumentId">Instrument, if given.</param>
/// <param name="Start">Start of the observation, if given.</param>
/// <param name="End">End of the observation, if given.</param>
public sealed record ImportRecord(
    int Index,
    long? BlockId,
    long? TelescopeId,
    long? InstrumentId,
    DateTimeOffset? Start,
    DateTimeOffset? End
);