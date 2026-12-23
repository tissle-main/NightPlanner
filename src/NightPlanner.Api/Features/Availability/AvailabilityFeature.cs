using FluentValidation;

namespace NightPlanner.Api.Features.Availability;

internal static class AvailabilityFeature
{
    public static IServiceCollection AddAvailability(this IServiceCollection services)
    {
        services.AddScoped<AvailabilityReader>();
        services.AddSingleton<IValidator<AvailabilityQuery>, AvailabilityQueryValidator>();
        return services;
    }
}