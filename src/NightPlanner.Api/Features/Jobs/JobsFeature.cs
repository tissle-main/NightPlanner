using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Jobs;

/// <summary>Endpoints for following and cancelling background jobs.</summary>
internal static partial class JobsFeature
{
    /// <summary>Logs a request to cancel a job.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="jobType">Type of the job.</param>
    /// <param name="status">Status of the job.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Cancellation of job {JobId} of type {JobType} requested, status {Status}")]
    private static partial void LogCancelRequested(ILogger logger, Guid jobId, string jobType, JobStatus status);

    /// <summary>Returns 404 for an unknown job.</summary>
    /// <param name="id">Identifier of the job.</param>
    /// <returns>The error response.</returns>
    private static ProblemHttpResult NotFound(Guid id)
    {
        return ProblemResults.NotFound(JobCodes.NotFound, "Job", id.ToString());
    }

    /// <summary>Returns the state of a job.</summary>
    /// <param name="id">Identifier of the job.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the job, or an error response.</returns>
    private static async Task<Results<Ok<JobResponse>, ProblemHttpResult>> GetAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        BackgroundJob? job = await db.BackgroundJobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == id, cancellationToken);
        return job is null ? NotFound(id) : TypedResults.Ok(JobResponse.From(job));
    }

    /// <summary>Cancels a waiting job or asks a running one to stop.</summary>
    /// <param name="id">Identifier of the job.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="timeProvider">Source of the current time.</param>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 202 with the job, or an error response.</returns>
    private static async Task<Results<Accepted<JobResponse>, ProblemHttpResult>> CancelAsync(
        Guid id,
        AppDbContext db,
        TimeProvider timeProvider,
        ILogger<BackgroundJob> logger,
        CancellationToken cancellationToken
    )
    {
        while(true)
        {
            BackgroundJob? job = await db.BackgroundJobs.SingleOrDefaultAsync(j => j.Id == id, cancellationToken);
            if(job is null)
            {
                return NotFound(id);
            }
            if(!JobTypes.IsCancellable(job.Type))
            {
                return ProblemResults.Conflict(JobCodes.NotCancellable, $"A job of type '{job.Type}' cannot be cancelled.");
            }
            if(job.Status is not (JobStatus.Queued or JobStatus.Running))
            {
                return ProblemResults.Conflict(JobCodes.AlreadyFinished, $"The job is already finished with status {job.Status}.");
            }
            job.RequestCancel(timeProvider.GetUtcNow());
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                LogCancelRequested(logger, job.Id, job.Type, job.Status);
                return TypedResults.Accepted(PathOf(job.Id), JobResponse.From(job));
            }
            catch(DbUpdateConcurrencyException)
            {
                //The worker has started or finished the job in the meantime, so the answer depends on its new status.
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>Returns the address of a job.</summary>
    /// <param name="id">Identifier of the job.</param>
    /// <returns>The address of a job.</returns>
    public static string PathOf(Guid id)
    {
        return $"/api/jobs/{id}";
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapJobsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/jobs/{id:guid}").WithTags("Jobs");
        group.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        group.ProducesProblem(StatusCodes.Status403Forbidden);
        group.ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/", GetAsync);
        RouteHandlerBuilder cancel = group.MapDelete("/", CancelAsync);
        cancel.ProducesProblem(StatusCodes.Status409Conflict);
        return app;
    }
}