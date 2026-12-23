using FluentValidation;
using NightPlanner.Api.Features.ObservationBlocks.Browse;
using NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;
using NightPlanner.Api.Features.ObservationBlocks.Submit;
using NightPlanner.Api.Features.ObservationBlocks.Withdraw;

namespace NightPlanner.Api.Features.ObservationBlocks;

internal static class ObservationBlocksFeature
{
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
    public static IEndpointRouteBuilder MapObservationBlocksEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapSubmitObservationBlocks();
        app.MapChangeDependencies();
        app.MapWithdraw();
        app.MapBrowseObservationBlocks();
        return app;
    }
}