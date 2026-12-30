using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Infrastructure.Idempotency;

/// <summary>Remembers the responses of requests that must not be executed twice.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
internal sealed class IdempotencyStore(AppDbContext thisDb, TimeProvider thisTimeProvider)
{
    /// <summary>Returns the stored response, or null after reserving the key for the current transaction.</summary>
    /// <typeparam name="TResponse">Type of the stored response.</typeparam>
    /// <param name="request">Request with the idempotency key.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The stored response, or null after reserving the key for the current transaction.</returns>
    /// <exception cref="DomainException">The key was already used for another request.</exception>
    public async Task<TResponse?> FindOrBeginAsync<TResponse>(IdempotentRequest request, CancellationToken cancellationToken) where TResponse : class
    {
        //Has to be the first statement of the transaction. The same key in another open transaction makes the insert wait for its end:
        //after a commit nothing is inserted and the stored response is returned, after a rollback the key is free again.
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        int inserted = await thisDb.Database.ExecuteSqlAsync(
            sql: $"""
                INSERT INTO idempotency_records (user_id, key, request, created_at)
                VALUES ({request.UserId}, {request.Key}, {request.Request}, {now})
                ON CONFLICT DO NOTHING
                """,
            cancellationToken: cancellationToken
        );
        if(inserted == 1)
        {
            return null;
        }
        IdempotencyRecord stored = await thisDb.IdempotencyRecords.AsNoTracking().SingleAsync(
            predicate: r => r.UserId == request.UserId && r.Key == request.Key,
            cancellationToken: cancellationToken
        );
        if(stored.Request != request.Request)
        {
            throw new DomainException(IdempotencyCodes.KeyReused, "The idempotency key was already used for another request.");
        }
        return JsonSerializer.Deserialize<TResponse>(stored.Response!, JsonSerializerOptions.Web);
    }

    /// <summary>Stores the response for repeated requests.</summary>
    /// <typeparam name="TResponse">Type of the response.</typeparam>
    /// <param name="request">Request with the idempotency key.</param>
    /// <param name="response">Response to store.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task CompleteAsync<TResponse>(IdempotentRequest request, TResponse response, CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(response, JsonSerializerOptions.Web);
        await thisDb.IdempotencyRecords.Where(r => r.UserId == request.UserId && r.Key == request.Key).ExecuteUpdateAsync(
            setPropertyCalls: s =>
            {
                s.SetProperty(r => r.Response, json);
            },
            cancellationToken: cancellationToken
        );
    }
}