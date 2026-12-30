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

/// <summary>Database of the application.</summary>
/// <param name="options">Settings of the database connection.</param>
internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    #region Instance
    /// <summary>Observatory sites.</summary>
    public DbSet<Site> Sites
    {
        get => base.Set<Site>();
    }

    /// <summary>Telescopes of all the sites.</summary>
    public DbSet<Telescope> Telescopes
    {
        get => base.Set<Telescope>();
    }

    /// <summary>Instruments with their compatible telescopes.</summary>
    public DbSet<Instrument> Instruments
    {
        get => base.Set<Instrument>();
    }

    /// <summary>Nights with the installed instruments.</summary>
    public DbSet<Night> Nights
    {
        get => base.Set<Night>();
    }

    /// <summary>Targets of observations.</summary>
    public DbSet<Target> Targets
    {
        get => base.Set<Target>();
    }

    /// <summary>Visibility of the targets by night.</summary>
    public DbSet<VisibilityWindow> VisibilityWindows
    {
        get => base.Set<VisibilityWindow>();
    }

    /// <summary>Science programs with their quotas.</summary>
    public DbSet<ScienceProgram> Programs
    {
        get => base.Set<ScienceProgram>();
    }

    /// <summary>Observation blocks with their dependencies.</summary>
    public DbSet<ObservationBlock> ObservationBlocks
    {
        get => base.Set<ObservationBlock>();
    }

    /// <summary>Series of repeated observations.</summary>
    public DbSet<CadenceSeries> CadenceSeries
    {
        get => base.Set<CadenceSeries>();
    }

    /// <summary>Weather forecast by site and hour.</summary>
    public DbSet<WeatherForecastHour> WeatherForecastHours
    {
        get => base.Set<WeatherForecastHour>();
    }

    /// <summary>Data about the Moon by site and hour.</summary>
    public DbSet<MoonHour> MoonHours
    {
        get => base.Set<MoonHour>();
    }

    /// <summary>Maintenance windows of the telescopes.</summary>
    public DbSet<MaintenanceWindow> MaintenanceWindows
    {
        get => base.Set<MaintenanceWindow>();
    }

    /// <summary>Plans with their assignments.</summary>
    public DbSet<NightPlan> NightPlans
    {
        get => base.Set<NightPlan>();
    }

    /// <summary>Imported past observations.</summary>
    public DbSet<ArchivedAssignment> ArchivedAssignments
    {
        get => base.Set<ArchivedAssignment>();
    }

    /// <summary>History of the published plans.</summary>
    public DbSet<PlanVersion> PlanVersions
    {
        get => base.Set<PlanVersion>();
    }

    /// <summary>Audit log of the changes of blocks.</summary>
    public DbSet<AuditEntry> AuditEntries
    {
        get => base.Set<AuditEntry>();
    }

    /// <summary>Blocks that did not get into a plan, with the reasons.</summary>
    public DbSet<UnscheduledPlanBlock> UnscheduledPlanBlocks
    {
        get => base.Set<UnscheduledPlanBlock>();
    }

    /// <summary>Stored responses of idempotent requests.</summary>
    public DbSet<IdempotencyRecord> IdempotencyRecords
    {
        get => base.Set<IdempotencyRecord>();
    }

    /// <summary>Queue of background jobs.</summary>
    public DbSet<BackgroundJob> BackgroundJobs
    {
        get => base.Set<BackgroundJob>();
    }

    /// <summary>Notifications of the users.</summary>
    public DbSet<Notification> Notifications
    {
        get => base.Set<Notification>();
    }
    #endregion

    #region Base
    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
    #endregion
}