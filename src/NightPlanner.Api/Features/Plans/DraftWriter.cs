using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Saves drafts.</summary>
/// <param name="thisDb">Database of the application.</param>
internal sealed class DraftWriter(AppDbContext thisDb)
{
    #region Static
    /// <summary>Command for the bulk insert of unplanned blocks.</summary>
    private const string CopyUnscheduledSql = "COPY unscheduled_plan_blocks (plan_id, observation_block_id, reason) FROM STDIN (FORMAT BINARY)";
    #endregion

    #region Instance
    /// <summary>Saves the unplanned blocks in bulk.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="unscheduled">Blocks that did not get into the plan.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task CopyUnscheduledAsync(Guid planId, IReadOnlyList<UnscheduledBlock> unscheduled, CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = (NpgsqlConnection)thisDb.Database.GetDbConnection();
        await using NpgsqlBinaryImporter importer = await connection.BeginBinaryImportAsync(CopyUnscheduledSql, cancellationToken);
        foreach(UnscheduledBlock block in unscheduled)
        {
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(planId, NpgsqlDbType.Uuid, cancellationToken);
            await importer.WriteAsync(block.BlockId, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(block.Reason, NpgsqlDbType.Varchar, cancellationToken);
        }
        await importer.CompleteAsync(cancellationToken);
    }

    /// <summary>Saves the draft within the current transaction and returns its identifier.</summary>
    /// <param name="nightId">Identifier of the night.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="draft">Draft to save.</param>
    /// <param name="now">Current time, UTC.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Identifier of the saved plan.</returns>
    public async Task<Guid> WriteAsync(
        int nightId,
        string strategy,
        NightPlanDraft draft,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        //Has to be called inside a transaction: the plan and its unscheduled blocks are written separately.
        NightPlan plan = new(nightId, now.ToWholeMinute(), strategy);
        foreach(DraftAssignment assignment in draft.Assignments)
        {
            plan.Assign(assignment.BlockId, assignment.TelescopeId, assignment.InstrumentId, assignment.Start, assignment.End);
        }
        thisDb.NightPlans.Add(plan);
        await thisDb.SaveChangesAsync(cancellationToken);
        await CopyUnscheduledAsync(plan.Id, draft.Unscheduled, cancellationToken);
        return plan.Id;
    }
    #endregion
}