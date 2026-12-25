using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;
using NightPlanner.Planning;
using Npgsql;
using NpgsqlTypes;

namespace NightPlanner.Api.Features.Plans;

internal sealed class DraftWriter(AppDbContext thisDb)
{
    #region Static
    private const string CopyUnscheduledSql = "COPY unscheduled_plan_blocks (plan_id, observation_block_id, reason) FROM STDIN (FORMAT BINARY)";
    #endregion

    #region Instance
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