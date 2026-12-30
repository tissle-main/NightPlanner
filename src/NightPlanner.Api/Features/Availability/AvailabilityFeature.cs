using FluentValidation;

namespace NightPlanner.Api.Features.Availability;

/// <summary>Registration of the search for free time.</summary>
internal static class AvailabilityFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddAvailability(this IServiceCollection services)
    {
        services.AddScoped<AvailabilityReader>();
        services.AddSingleton<IValidator<AvailabilityQuery>, AvailabilityQueryValidator>();
        return services;
    }
}