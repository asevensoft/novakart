using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace NovaKart.WebApi.IntegrationTests;

internal static class TestJwt
{
    public const string Issuer = "https://issuer.novakart.test";
    public const string Audience = "novakart-tests";
    public static string PrivateKeyPem { get; } = CreatePrivateKey();

    public static RsaSecurityKey CreateKey(string? pem = null)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem ?? PrivateKeyPem);
        return new RsaSecurityKey(rsa.ExportParameters(true));
    }

    public static string CreatePrivateKey()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    public static string CreateToken(Guid userId, string scenario = "valid")
    {
        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = scenario == "invalid-subject" ? "not-a-guid" : userId.ToString(),
            ["role"] = scenario == "admin" ? "admin" : "user",
            ["jti"] = Guid.NewGuid().ToString()
        };
        if (scenario == "no-role")
        {
            claims.Remove("role");
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = scenario == "issuer" ? "https://wrong.test" : Issuer,
            Audience = scenario == "audience" ? "wrong-audience" : Audience,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = scenario == "future" ? now.AddMinutes(10) : now.AddMinutes(-10),
            Expires = scenario == "expired" ? now.AddMinutes(-2) : now.AddMinutes(15),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                CreateKey(scenario == "signature" ? CreatePrivateKey() : null),
                scenario == "algorithm" ? SecurityAlgorithms.RsaSha512 : SecurityAlgorithms.RsaSha256)
        };
        if (scenario == "unsigned")
        {
            descriptor.SigningCredentials = null;
        }

        if (scenario == "no-expiry")
        {
            descriptor.Expires = null;
        }

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }
}
