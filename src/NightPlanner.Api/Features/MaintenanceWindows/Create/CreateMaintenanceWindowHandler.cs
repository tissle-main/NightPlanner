using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Replan;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

/// <summary>Adds a maintenance window and adapts the published plans to it.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisOpener">Opens the plans for a change.</param>
/// <param name="thisReplanner">Adapts the published plans.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class CreateMaintenanceWindowHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanReplanner thisReplanner,
    TimeProvider thisTimeProvider,
    ILogger<CreateMaintenanceWindowHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs a new window.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="windowId">Identifier of the maintenance window.</param>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="nights">Number of nights.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Added maintenance window {WindowId} of telescope {TelescopeId}: {Nights} plans checked")]
    private static partial void LogCreated(ILogger logger, int windowId, int telescopeId, int nights);

    /// <summary>Logs a plan changed because of the window.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="windowId">Identifier of the maintenance window.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="removed">Number of removed assignments.</param>
    /// <param name="added">Number of added items.</param>
    /// <param name="unchanged">Number of assignments that stayed in place.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Maintenance window {WindowId} changed plan {PlanId}: {Removed} removed, {Added} added, {Unchanged} unchanged"
    )]
    private static partial void LogReplanned(ILogger logger, int windowId, Guid planId, int removed, int added, int unchanged);

    /// <summary>Throws when the telescope is making an observation that gets into the window.</summary>
    /// <param name="window">New maintenance window.</param>
    /// <param name="plans">Opened plans.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="DomainException">The telescope is making an observation that gets into the window.</exception>
    private static void RequireNoRunning(MaintenanceWindow window, IReadOnlyList<OpenedPlan> plans, DateTimeOffset now)
    {
        IEnumerable<(OpenedPlan Opened, Assignment Assignment)> onTelescope = plans.SelectMany(
            collectionSelector: p => p.Plan.Assignments.Where(a => a.TelescopeId == window.TelescopeId),
            resultSelector: static (OpenedPlan Opened, Assignment Assignment)(OpenedPlan opened, Assignment assignment) =>
            {
                return (opened, assignment);
            }
        );
        foreach((OpenedPlan opened, Assignment assignment) in onTelescope)
        {
            ObservationBlock block = opened.Blocks[assignment.ObservationBlockId];
            if(block.Status == ObservationBlockStatus.InProgress)
            {
                TimeInterval planned = new(assignment.Start, assignment.End);
                window.RequireNoRunning(block.Id, planned, block.StartedAt ?? assignment.Start, now);
            }
        }
    }
    #endregion

    #region Instance
    /// <summary>Locks the affected nights and loads their published plans.</summary>
    /// <param name="window">New maintenance window.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The opened published plans of the affected nights.</returns>
    private async Task<IReadOnlyList<OpenedPlan>> OpenPlansAsync(MaintenanceWindow window, CancellationToken cancellationToken)
    {
        //Also the nights without a published plan: one may be being published right now without this window.
        //And the nights that end shortly before it: a block that is being started there right now can still run when the window begins.
        DateTimeOffset reach = window.Start.AddMinutes(-ObservationBlock.MaxDurationMinutes);
        IQueryable<int> siteIds = thisDb.Telescopes.Where(t => t.Id == window.TelescopeId).Select(t => t.SiteId);
        IQueryable<Night> affected = thisDb.Nights.Where(n => siteIds.Contains(n.SiteId) && n.Start < window.End && n.End > reach);

        //And the nights with a running observation: it can go on long after its night has ended.
        IQueryable<int> running = thisDb.ObservationBlocks.Where(o => o.Status == ObservationBlockStatus.InProgress).Select(o => o.Id);
        IQueryable<NightPlan> observing = thisDb.NightPlans.Where(
            p => p.Assignments.Any(a => a.TelescopeId == window.TelescopeId && running.Contains(a.ObservationBlockId))
        );
        IQueryable<int> observed = observing.Select(p => p.NightId);
        int[] nightIds = await affected.Select(n => n.Id).Union(observed).ToArrayAsync(cancellationToken);
        IReadOnlyList<OpenedPlan> plans = await thisOpener.OpenForReplanningAsync(nightIds, cancellationToken);
        return plans.OrderBy(p => p.Night.Start).ToList();
    }

    /// <summary>Saves the window together with the changes of the plans.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="userId">Identifier of the user who makes the change.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The added window with the changes of the plans.</returns>
    public async Task<CreatedMaintenanceWindowResponse> HandleAsync(
        int telescopeId,
        CreateMaintenanceWindowRequest request,
        string userId,
        CancellationToken cancellationToken
    )
    {
        MaintenanceWindow window = new(telescopeId, request.Start!.Value, request.End!.Value);
        window.RequireNotEnded(thisTimeProvider.GetUtcNow());

        //Leaving without a commit rolls everything back, so a running observation leaves neither the window nor a changed plan.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        thisDb.MaintenanceWindows.Add(window);
        await thisDb.SaveChangesAsync(cancellationToken);
        IReadOnlyList<OpenedPlan> plans = await OpenPlansAsync(window, cancellationToken);

        //Read again after the locks: the wait can be long enough for another block to start.
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        RequireNoRunning(window, plans, now);
        ReplanTrigger trigger = new(RuleCodes.Maintenance, ReturnReason.Maintenance, PlanVersionCause.Maintenance, userId);
        IReadOnlyList<ReplannedNight> replanned = await thisReplanner.ReplanAsync(
            plans: plans.Where(p => p.Night.End > now && p.Night.Interval.Overlaps(window.Interval)).ToList(),
            trigger: trigger,
            cancellationToken: cancellationToken
        );
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogCreated(thisLogger, window.Id, telescopeId, replanned.Count);
        foreach(ReplannedNight night in replanned)
        {
            LogReplanned(
                logger: thisLogger,
                windowId: window.Id,
                planId: night.Opened.Plan.Id,
                removed: night.Removal.Removed.Count,
                added: night.Refill.Added.Count,
                unchanged: night.Unchanged
            );
        }
        return new CreatedMaintenanceWindowResponse(
            Window: new MaintenanceWindowResponse(window.Id, window.TelescopeId, window.Start, window.End),
            Nights: replanned.Select(r => r.ToResponse()).ToList()
        );
    }
    #endregion
}