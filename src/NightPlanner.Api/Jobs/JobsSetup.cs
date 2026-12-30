namespace NightPlanner.Api.Jobs;

/// <summary>Registration of background jobs.</summary>
internal static class JobsSetup
{
    /// <summary>Registers the queue and, when they are enabled, the workers.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <param name="configuration">Configuration of the application.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JobOptions>(configuration.GetSection(JobOptions.SectionName));
        services.AddSingleton<JobSignal>();
        services.AddSingleton<JobMetrics>();
        services.AddSingleton<JobRunner>();
        services.AddScoped<JobQueue>();
        services.AddScoped<JobProgress>();
        if(JobOptions.AreEnabled(configuration))
        {
            services.AddHostedService<JobWorker>();
        }
        return services;
    }
}