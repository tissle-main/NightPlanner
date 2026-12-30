using System.Text.Json;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Jobs;

/// <summary>State of a background job.</summary>
/// <param name="JobId">Identifier of the job.</param>
/// <param name="Type">Type of the job.</param>
/// <param name="Status">Current status.</param>
/// <param name="Progress">Completed part, from 0 to 1.</param>
/// <param name="StartedAt">Start of the last attempt; null before the first one.</param>
/// <param name="FinishedAt">End of the job; null while it is not finished.</param>
/// <param name="Result">Result of a completed job.</param>
/// <param name="Error">Error of a failed job.</param>
internal sealed record JobResponse(
    Guid JobId,
    string Type,
    string Status,
    decimal Progress,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    JsonElement? Result,
    JobErrorResponse? Error
)
{
    /// <summary>Converts a job to a response.</summary>
    /// <param name="job">Job to convert.</param>
    /// <returns>The converted response.</returns>
    public static JobResponse From(BackgroundJob job)
    {
        return new JobResponse(
            JobId: job.Id,
            Type: job.Type,
            Status: job.Status.ToString(),
            Progress: (decimal)job.Progress / BackgroundJob.MaxProgress,
            StartedAt: job.StartedAt,
            FinishedAt: job.FinishedAt,
            Result: job.Result is null ? null : JsonSerializer.Deserialize<JsonElement>(job.Result),
            Error: job.ErrorCode is null ? null : new JobErrorResponse(job.ErrorCode, job.ErrorMessage!)
        );
    }
}