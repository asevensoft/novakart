using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NovaKart.Application.Dtos.Products;
using NovaKart.Infraestructure.Caching;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class RedisIntegrationTests
{
    [Fact]
    public async Task RealRedisRoundTrip_ExpiresWithoutSliding_AndRecoversAfterOutage()
    {
        await using var container = new ContainerBuilder("redis:7.4-alpine")
            .WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379))
            .Build();
        await container.StartAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = $"{container.Hostname}:{container.GetMappedPublicPort(6379)},abortConnect=false,connectTimeout=500,asyncTimeout=500";
            options.InstanceName = $"test:{Guid.NewGuid()}:";
        });
        await using var provider = services.BuildServiceProvider();
        var cache = new RedisCacheService(provider.GetRequiredService<IDistributedCache>(), NullLogger<RedisCacheService>.Instance);
        var value = new GetProductsResponse([], 0, 1, 20);
        await cache.SetAsync("roundtrip", value, TimeSpan.FromSeconds(2), default);
        var read = await cache.GetAsync<GetProductsResponse>("roundtrip", default);
        Assert.NotNull(read);
        Assert.Equal(value.PageSize, read.PageSize);
        // Repeated reads must not renew absolute expiration.
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (await cache.GetAsync<GetProductsResponse>("roundtrip", default) is not null)
        {
            Assert.True(DateTime.UtcNow < deadline, "Cache entry did not expire");
            await Task.Delay(100);
        }
        // Pause commands without changing Docker's dynamically assigned endpoint.
        var paused = await container.ExecAsync(["redis-cli", "CLIENT", "PAUSE", "5000", "ALL"]);
        Assert.Equal(0, paused.ExitCode);
        Assert.Null(await cache.GetAsync<GetProductsResponse>("roundtrip", default));
        await cache.SetAsync("roundtrip", value, TimeSpan.FromSeconds(2), default);
        deadline = DateTime.UtcNow.AddSeconds(15);
        do
        {
            await cache.SetAsync("recovered", value, TimeSpan.FromSeconds(10), default);
            if (await cache.GetAsync<GetProductsResponse>("recovered", default) is not null) return;
            await Task.Delay(200);
        } while (DateTime.UtcNow < deadline);
        Assert.Fail("Redis did not recover after pause");
    }
}
