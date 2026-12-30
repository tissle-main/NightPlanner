using FluentValidation;

namespace NightPlanner.Api.Features.MoonData;

/// <summary>Registration of the Moon data feature.</summary>
internal static class MoonDataFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddMoonData(this IServiceCollection services)
    {
        services.AddScoped<SubmitMoonDataHandler>();
        services.AddSingleton<IValidator<SubmitMoonDataRequest>, SubmitMoonDataValidator>();
        return services;
    }
}