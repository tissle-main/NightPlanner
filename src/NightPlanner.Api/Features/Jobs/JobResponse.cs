using System.Text.Json;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.Features.Jobs;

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