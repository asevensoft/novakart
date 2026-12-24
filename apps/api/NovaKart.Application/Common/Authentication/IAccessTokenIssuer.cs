using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Entities;

namespace NovaKart.Application.Common.Authentication;

public interface IAccessTokenIssuer
{
    AccessTokenResponse Issue(User user);
}
