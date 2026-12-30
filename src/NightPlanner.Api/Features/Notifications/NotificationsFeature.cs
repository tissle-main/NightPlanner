using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Notifications;

/// <summary>Endpoint for reading the user's own notifications.</summary>
internal static class NotificationsFeature
{
    /// <summary>Converts a notification to a response.</summary>
    /// <param name="notification">Notification to convert.</param>
    /// <returns>The converted response.</returns>
    private static NotificationResponse ToResponse(Notification notification)
    {
        return new NotificationResponse(
            Id: notification.Id,
            Kind: notification.Kind.ToString(),
            ProgramId: notification.ProgramId,
            SeriesId: notification.SeriesId,
            Message: notification.Message,
            CreatedAt: notification.CreatedAt
        );
    }

    /// <summary>Returns a page of the notifications of the current user.</summary>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="page">Page number, starting from one.</param>
    /// <param name="pageSize">Number of items on a page.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
    private static async Task<Results<Ok<PageResponse<NotificationResponse>>, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = PageRequest.DefaultPageSize
    )
    {
        if(!PageRequest.IsValid(page, pageSize))
        {
            return PageRequest.Invalid();
        }
        string userId = user.RequireUserId();
        IQueryable<Notification> own = db.Notifications.AsNoTracking().Where(n => n.RecipientId == userId);
        int total = await own.CountAsync(cancellationToken);
        IQueryable<Notification> newest = own.OrderByDescending(n => n.Id).Skip((page - 1) * pageSize).Take(pageSize);
        List<Notification> items = await newest.ToListAsync(cancellationToken);
        return TypedResults.Ok(new PageResponse<NotificationResponse>(items.Select(ToResponse).ToList(), page, pageSize, total));
    }

    /// <summary>Maps the endpoints of the feature.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/notifications", ListAsync);
        endpoint.WithTags("Notifications");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.PrincipalInvestigator);
        });
        return app;
    }
}