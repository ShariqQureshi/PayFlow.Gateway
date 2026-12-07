using System.Text.Json;
using Microsoft.Extensions.Logging;
using PayFlow.Application.Abstractions;
using PayFlow.Application.Contracts;
using StackExchange.Redis;

namespace PayFlow.Infrastructure.Caching;

/// <summary>
/// Distributed idempotency cache backed by Redis with graceful degradation
/// so transient Redis issues fall back to durable SQL idempotency lookup.
/// </summary>
public sealed class RedisIdempotencyStore : IIdempotencyStore
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisIdempotencyStore> _logger;

    public RedisIdempotencyStore(IConnectionMultiplexer redis, ILogger<RedisIdempotencyStore> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<PaymentResponse?> GetCachedResponseAsync(string cacheKey, CancellationToken cancellationToken = default)
    {
        try
        {
            var db = _redis.GetDatabase();
            var value = await db.StringGetAsync(cacheKey);
            return value.HasValue ? JsonSerializer.Deserialize<PaymentResponse>(value!) : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis lookup failed for idempotency key {CacheKey}; falling back to database.", cacheKey);
            return null;
        }
    }

    public async Task SetCachedResponseAsync(
        string cacheKey,
        PaymentResponse response,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var db = _redis.GetDatabase();
            var serialized = JsonSerializer.Serialize(response);
            await db.StringSetAsync(cacheKey, serialized, ttl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis write failed for idempotency key {CacheKey}; durable record remains in SQL.", cacheKey);
        }
    }
}
