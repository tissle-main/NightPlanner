using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.IntegrationTests.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;

namespace NightPlanner.Api.IntegrationTests.ObservationBlocks;

internal sealed record ProgramScenario(int ProgramId, string Owner, int TargetId, int InstrumentId, string Filter)
{
    #region Static
    public static async Task<ProgramScenario> CreateAsync(ApiFactory factory, CancellationToken cancellationToken)
    {
        //A program of its own PI, a target and an instrument with capabilities that no other test uses.
        string suffix = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Site site = new($"Site {suffix}", "UTC");
        db.Sites.Add(site);
        await db.SaveChangesAsync(cancellationToken);
        ScienceProgram program = new($"Program {suffix}", ProgramCategory.B, $"pi-{suffix}", allocatedMinutes: 6000);
        Target target = new($"Target {suffix}", rightAscensionDeg: 10d, declinationDeg: 20d);
        Instrument instrument = new(site.Id, $"IMG {suffix}", ["imaging", $"filter:{suffix}"]);
        db.AddRange(program, target, instrument);
        await db.SaveChangesAsync(cancellationToken);
        return new ProgramScenario(program.Id, program.PrincipalInvestigatorId, target.Id, instrument.Id, $"filter:{suffix}");
    }
    #endregion

    #region Instance
    public NewObservationBlock Block(string? clientKey = null, params NewDependency[] dependencies)
    {
        return new NewObservationBlock(
            ClientKey: clientKey,
            TargetId: TargetId,
            DurationMinutes: 60,
            RequiredCapabilities: ["imaging", Filter],
            MaxCloudCover: 30m,
            MaxSeeing: 1.2m,
            EarliestStart: null,
            LatestStart: null,
            Dependencies: dependencies
        );
    }
    public async Task<int> StoreBlockAsync(ApiFactory factory, bool withdrawn, CancellationToken cancellationToken)
    {
        //Stores a block directly, for states that the API cannot produce yet.
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ObservationBlock block = new(
            programId: ProgramId,
            targetId: TargetId,
            durationMinutes: 60,
            requiredCapabilities: ["imaging"],
            maxCloudCover: 30m,
            maxSeeing: 1.2m,
            earliestStart: null,
            latestStart: null,
            submittedAt: new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero)
        );
        if(withdrawn)
        {
            int programId = ProgramId;
            block.Withdraw(await db.Programs.SingleAsync(p => p.Id == programId, cancellationToken));
        }
        db.ObservationBlocks.Add(block);
        await db.SaveChangesAsync(cancellationToken);
        return block.Id;
    }
    #endregion
}