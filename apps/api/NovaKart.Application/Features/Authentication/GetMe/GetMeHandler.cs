using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Interfaces;

namespace NovaKart.Application.Features.Authentication.GetMe;

public sealed class GetMeHandler(IUserRepository users) : IRequestHandler<GetMeQuery, Result<AuthUserResponse>>
{
    public async ValueTask<Result<AuthUserResponse>> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(request.UserId, cancellationToken);
        return user is null
            ? Error.Unauthorized("Auth.UserNotFound", "The authenticated user no longer exists.")
            : AuthUserResponse.FromUser(user);
    }
}
