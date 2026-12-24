using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Common.Authentication;
using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Entities;
using NovaKart.Domain.Interfaces;

namespace NovaKart.Application.Features.Authentication.Signin;

public sealed class SigninHandler(IUserRepository users, IPasswordService passwords, IAccessTokenIssuer tokens)
    : IRequestHandler<SigninCommand, Result<AccessTokenResponse>>
{
    public async ValueTask<Result<AccessTokenResponse>> Handle(SigninCommand request, CancellationToken cancellationToken)
    {
        var user = await users.GetByEmailAsync(request.Email, cancellationToken);
        if (user is null)
        {
            // Perform password work for missing accounts too, without revealing account existence.
            passwords.Hash(new User(), request.Password);
            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid email or password.");
        }

        if (!passwords.Verify(user, request.Password, out var needsRehash))
        {
            return Error.Unauthorized("Auth.InvalidCredentials", "Invalid email or password.");
        }

        if (needsRehash)
        {
            user.PasswordHash = passwords.Hash(user, request.Password);
            await users.SaveChangesAsync(cancellationToken);
        }

        return tokens.Issue(user);
    }
}
