using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Instruments;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Health;
using NightPlanner.Api.Persistence;
using NightPlanner.Api.Seeding;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddErrorHandling();
builder.Services.AddOpenApi();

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
app.UseErrorHandling();

app.MapOpenApi();
app.MapScalarApiReference();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "NightPlanner API v1");
});
app.MapHealthEndpoints();
app.MapSitesEndpoints();
app.MapTelescopesEndpoints();
app.MapInstrumentsEndpoints();
app.MapProgramsEndpoints();

await app.RunAsync();
return 0;