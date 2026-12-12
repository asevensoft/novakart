using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using NovaKart.Application.Common.Caching;
using StackExchange.Redis;

namespace NovaKart.Infraestructure.Caching;

public sealed class RedisCacheService(
    IDistributedCache cache,
    ILogger<RedisCacheService> logger) : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key,
        CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var json = await cache.GetStringAsync(key, cancellationToken);
            var value = json is null
                ? null
                : JsonSerializer.Deserialize<T>(json, JsonOptions);
            logger.LogDebug("Cache {Outcome} for {Key}",
                value is null ? "miss" : "hit", key);
            return value;
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Invalid cache JSON for {Key}", key);
            await RemoveAsync(key, cancellationToken);
            return null;
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning(exception, "Cache read failed for {Key}", key);
            return null;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan lifetime,
        CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();

        var json = JsonSerializer.Serialize(value, JsonOptions);
        try
        {
            await cache.SetStringAsync(key, json,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = lifetime
                }, cancellationToken);
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning(exception, "Cache write failed for {Key}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await cache.RemoveAsync(key, cancellationToken);
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning(exception, "Cache removal failed for {Key}", key);
        }
    }

    private static bool IsCacheFailure(Exception exception) =>
        exception is RedisException or TimeoutException;
}
