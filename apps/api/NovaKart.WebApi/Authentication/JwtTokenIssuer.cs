using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NovaKart.Application.Common.Authentication;
using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Entities;

namespace NovaKart.WebApi.Authentication;

public sealed class JwtTokenIssuer(JwtSettings settings, SigningCredentials credentials, TimeProvider timeProvider)
    : IAccessTokenIssuer
{
    public AccessTokenResponse Issue(User user)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(settings.LifetimeMinutes),
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
                ["role"] = user.Role.ToString().ToLowerInvariant()
            }
        });
        return new AccessTokenResponse(token, "Bearer", settings.LifetimeMinutes * 60);
    }
}
