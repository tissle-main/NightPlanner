using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Jobs;

internal static partial class JobsFeature
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Cancellation of job {JobId} of type {JobType} requested, status {Status}")]
    private static partial void LogCancelRequested(ILogger logger, Guid jobId, string jobType, JobStatus status);

    private static ProblemHttpResult NotFound(Guid id)
    {
        return ProblemResults.NotFound(JobCodes.NotFound, "Job", id.ToString());
    }
    private static async Task<Results<Ok<JobResponse>, ProblemHttpResult>> GetAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        BackgroundJob? job = await db.BackgroundJobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == id, cancellationToken);
        return job is null ? NotFound(id) : TypedResults.Ok(JobResponse.From(job));
    }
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
    public static string PathOf(Guid id)
    {
        return $"/api/jobs/{id}";
    }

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