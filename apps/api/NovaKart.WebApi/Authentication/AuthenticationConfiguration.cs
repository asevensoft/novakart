using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NovaKart.Application.Common.Authentication;

namespace NovaKart.WebApi.Authentication;

public static class AuthenticationConfiguration
{
    public const string UserPolicy = "User";

    public static IServiceCollection AddNovaKartAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (string.IsNullOrWhiteSpace(settings.Issuer) || string.IsNullOrWhiteSpace(settings.Audience)
            || string.IsNullOrWhiteSpace(settings.PrivateKeyPem) || settings.LifetimeMinutes is < 1 or > 60)
        {
            throw new InvalidOperationException(
                "Jwt:Issuer, Jwt:Audience and Jwt:PrivateKeyPem are required; Jwt:LifetimeMinutes must be between 1 and 60.");
        }

        using var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(settings.PrivateKeyPem.Replace("\\n", "\n"));
            if (rsa.KeySize < 2048)
            {
                throw new CryptographicException("RSA key must contain at least 2048 bits.");
            }

            services.AddSingleton(new SigningCredentials(new RsaSecurityKey(rsa.ExportParameters(true)), SecurityAlgorithms.RsaSha256));
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException)
        {
            throw new InvalidOperationException("Jwt:PrivateKeyPem must be a valid RSA private key of at least 2048 bits.");
        }

        var validationKey = new RsaSecurityKey(rsa.ExportParameters(false));
        services.AddSingleton(settings);
        services.AddSingleton<IAccessTokenIssuer, JwtTokenIssuer>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = settings.Issuer,
                ValidateAudience = true,
                ValidAudience = settings.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = validationKey,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
                RoleClaimType = "role"
            };
        });
        services.AddAuthorizationBuilder().AddPolicy(UserPolicy, policy => policy.RequireAuthenticatedUser().RequireRole("user"));
        return services;
    }
}
