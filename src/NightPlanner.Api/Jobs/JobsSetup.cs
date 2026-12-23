namespace NightPlanner.Api.Jobs;

internal static class JobsSetup
{
    public static IServiceCollection AddJobs(this IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(JobOptions.SectionName);
        services.Configure<JobOptions>(section);
        services.AddSingleton<JobSignal>();
        services.AddSingleton<JobMetrics>();
        services.AddSingleton<JobRunner>();
        services.AddScoped<JobQueue>();
        JobOptions options = section.Get<JobOptions>() ?? new();
        if(options.Enabled)
        {
            services.AddHostedService<JobWorker>();
        }
        return services;
    }
}