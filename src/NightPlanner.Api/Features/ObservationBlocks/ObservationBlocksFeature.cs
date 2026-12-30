using FluentValidation;
using NightPlanner.Api.Features.ObservationBlocks.Browse;
using NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Features.ObservationBlocks.Withdraw;

namespace NightPlanner.Api.Features.ObservationBlocks;

/// <summary>Registration of the observation block feature.</summary>
internal static class ObservationBlocksFeature
{
    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">Collection to which the services are added.</param>
    /// <returns>The same collection, so that calls can be chained.</returns>
    public static IServiceCollection AddObservationBlocks(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<SubmitObservationBlocksRequest>, SubmitObservationBlocksValidator>();
        services.AddSingleton<IValidator<ChangeDependenciesRequest>, ChangeDependenciesValidator>();
        services.AddScoped<BlockOwnerReader>();
        services.AddScoped<SubmitObservationBlocksHandler>();
        services.AddScoped<ChangeDependenciesHandler>();
        services.AddScoped<WithdrawHandler>();
        return services;
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapObservationBlocksEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitObservationBlocks();
        app.MapChangeDependencies();
        app.MapWithdraw();
        app.MapBrowseObservationBlocks();
        return app;
    }
}