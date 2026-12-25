using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Assignments;
using NightPlanner.Api.Features.Audit;
using NightPlanner.Api.Features.Auth;
using NightPlanner.Api.Features.Availability;
using NightPlanner.Api.Features.Forecasts;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.MaintenanceWindows;
using NightPlanner.Api.Features.MoonData;
using NightPlanner.Api.Features.NightConfigurations;
using NightPlanner.Api.Features.Notifications;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Features.Reports;
using NightPlanner.Api.Features.ScheduleImports;
using NightPlanner.Api.Features.Series;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Features.TargetsOfOpportunity;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Features.WeatherUpdates;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Health;
using NightPlanner.Api.Infrastructure.Observability;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Api.Seeding;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Logging.AddApiLogging();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddErrorHandling();
builder.Services.AddApiSecurity(builder.Configuration);
builder.Services.AddObservationBlocks();
builder.Services.AddPlans();
builder.Services.AddNightConfigurations();
builder.Services.AddAssignments();
builder.Services.AddForecasts();
builder.Services.AddSeries(builder.Configuration);
builder.Services.AddTargetsOfOpportunity();
builder.Services.AddAvailability();
builder.Services.AddReports();
builder.Services.AddScheduleImports(builder.Configuration);
builder.Services.AddJobs(builder.Configuration);
builder.Services.AddWeatherUpdates();
builder.Services.AddMoonData();
builder.Services.AddMaintenanceWindows();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
});

string connectionString = builder.Configuration.GetConnectionString("Default") ?? throw new InvalidOperationException(
    message: "Connection string 'Default' is not configured."
);
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
});
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: [HealthEndpoints.ReadyTag]);

WebApplication app = builder.Build();
if(args is [SeedCommand.Name, ..])
{
    return await SeedCommand.RunAsync(app.Services, args[1..], CancellationToken.None);
}
if(app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateDatabaseAsync(CancellationToken.None);
}
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseErrorHandling();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "NightPlanner API v1");
});
app.UseApiSecurity();

app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference().AllowAnonymous();
app.MapHealthEndpoints();
AuthEndpoints.MapAuthEndpoints(app);
app.MapSitesEndpoints();
app.MapTelescopesEndpoints();
app.MapInstrumentsEndpoints();
app.MapProgramsEndpoints();
app.MapObservationBlocksEndpoints();
app.MapPlansEndpoints();
app.MapNightConfigurationsEndpoints();
app.MapAssignmentsEndpoints();
app.MapForecastsEndpoints();
app.MapJobsEndpoints();
app.MapSeriesEndpoints();
app.MapNotificationsEndpoints();
app.MapTargetsOfOpportunityEndpoints();
app.MapAvailabilityEndpoints();
app.MapReportsEndpoints();
app.MapScheduleImportsEndpoints();
app.MapWeatherUpdatesEndpoints();
app.MapMoonDataEndpoints();
app.MapMaintenanceWindowsEndpoints();
app.MapAuditEndpoints();

await app.RunAsync();
return 0;