using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Jobs;
using NightPlanner.Domain.Archive;
using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Sites;
using NightPlanner.Domain.Targets;
using NightPlanner.Domain.Weather;

namespace NightPlanner.Api.Persistence;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    #region Instance
    public DbSet<Site> Sites
    {
        get => base.Set<Site>();
    }
    public DbSet<Telescope> Telescopes
    {
        get => base.Set<Telescope>();
    }
    public DbSet<Instrument> Instruments
    {
        get => base.Set<Instrument>();
    }
    public DbSet<Night> Nights
    {
        get => base.Set<Night>();
    }
    public DbSet<Target> Targets
    {
        get => base.Set<Target>();
    }
    public DbSet<VisibilityWindow> VisibilityWindows
    {
        get => base.Set<VisibilityWindow>();
    }
    public DbSet<ScienceProgram> Programs
    {
        get => base.Set<ScienceProgram>();
    }
    public DbSet<ObservationBlock> ObservationBlocks
    {
        get => base.Set<ObservationBlock>();
    }
    public DbSet<CadenceSeries> CadenceSeries
    {
        get => base.Set<CadenceSeries>();
    }
    public DbSet<WeatherForecastHour> WeatherForecastHours
    {
        get => base.Set<WeatherForecastHour>();
    }
    public DbSet<MoonHour> MoonHours
    {
        get => base.Set<MoonHour>();
    }
    public DbSet<MaintenanceWindow> MaintenanceWindows
    {
        get => base.Set<MaintenanceWindow>();
    }
    public DbSet<NightPlan> NightPlans
    {
        get => base.Set<NightPlan>();
    }
    public DbSet<ArchivedAssignment> ArchivedAssignments
    {
        get => base.Set<ArchivedAssignment>();
    }
    public DbSet<PlanVersion> PlanVersions
    {
        get => base.Set<PlanVersion>();
    }
    public DbSet<AuditEntry> AuditEntries
    {
        get => base.Set<AuditEntry>();
    }
    public DbSet<UnscheduledPlanBlock> UnscheduledPlanBlocks
    {
        get => base.Set<UnscheduledPlanBlock>();
    }
    public DbSet<IdempotencyRecord> IdempotencyRecords
    {
        get => base.Set<IdempotencyRecord>();
    }
    public DbSet<BackgroundJob> BackgroundJobs
    {
        get => base.Set<BackgroundJob>();
    }
    public DbSet<Notification> Notifications
    {
        get => base.Set<Notification>();
    }
    #endregion

    #region Base
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
    #endregion
}