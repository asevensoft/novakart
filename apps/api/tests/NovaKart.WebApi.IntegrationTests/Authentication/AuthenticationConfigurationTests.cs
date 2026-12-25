using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NovaKart.WebApi.Authentication;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class AuthenticationConfigurationTests
{
    [Theory]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", " ")]
    [InlineData("Jwt:PrivateKeyPem", "")]
    [InlineData("Jwt:PrivateKeyPem", "invalid PEM")]
    [InlineData("Jwt:LifetimeMinutes", "0")]
    [InlineData("Jwt:LifetimeMinutes", "61")]
    public void InvalidConfiguration_FailsBeforeServingRequests(string key, string value)
    {
        var values = ValidSettings();
        values[key] = value;
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddNovaKartAuthentication(config));
    }

    [Fact]
    public void EscapedPemAndDefaultLifetime_AreSupported()
    {
        var values = ValidSettings();
        values["Jwt:PrivateKeyPem"] = TestJwt.PrivateKeyPem.Replace("\n", "\\n");
        var services = new ServiceCollection();
        services.AddNovaKartAuthentication(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        using var provider = services.BuildServiceProvider();
        Assert.Equal(15, provider.GetRequiredService<JwtSettings>().LifetimeMinutes);
    }

    private static Dictionary<string, string?> ValidSettings() => new()
    {
        ["Jwt:Issuer"] = TestJwt.Issuer,
        ["Jwt:Audience"] = TestJwt.Audience,
        ["Jwt:PrivateKeyPem"] = TestJwt.PrivateKeyPem
    };
}
