using FluentValidation;

namespace NightPlanner.Api.Features.MoonData;

internal static class MoonDataFeature
{
    public static IServiceCollection AddMoonData(this IServiceCollection services)
    {
        services.AddScoped<SubmitMoonDataHandler>();
        services.AddSingleton<IValidator<SubmitMoonDataRequest>, SubmitMoonDataValidator>();
        return services;
    }
}