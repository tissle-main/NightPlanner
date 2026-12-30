namespace NightPlanner.Api.Jobs;

/// <summary>Status of a background job.</summary>
internal enum JobStatus
{
    /// <summary>Waits for a worker.</summary>
    Queued,

    /// <summary>Is being done.</summary>
    Running,

    /// <summary>Finished successfully.</summary>
    Completed,

    /// <summary>Finished with an error.</summary>
    Failed,

    /// <summary>Was cancelled by a user.</summary>
    Cancelled,
}