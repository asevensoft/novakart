using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NovaKart.Application.Common.Caching;
using NovaKart.Infraestructure;
using NovaKart.Infraestructure.Caching;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class CacheConfigurationTests
{
    [Fact]
    public void ConfigurationUsesBothRedisVariables()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REDIS_CONNECTION_STRING"] = "localhost:6379,abortConnect=false",
            ["REDIS_INSTANCE_NAME"] = "test:configured:"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
        Assert.Equal(config["REDIS_CONNECTION_STRING"], options.Configuration);
        Assert.Equal("test:configured:", options.InstanceName);
        using var scope = provider.CreateScope();
        Assert.IsType<RedisCacheService>(scope.ServiceProvider.GetRequiredService<ICacheService>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingConnectionFailsAtRegistration(string? connection)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["REDIS_CONNECTION_STRING"] = connection }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(config));
        Assert.Contains("REDIS_CONNECTION_STRING", error.Message);
    }
}
