using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Common.Authentication;
using NovaKart.Application.Dtos.Users;
using NovaKart.Domain.Entities;
using NovaKart.Domain.Enums;
using NovaKart.Domain.Interfaces;

namespace NovaKart.Application.Features.Authentication.Signup;

public sealed class SignupHandler(IUserRepository users, IPasswordService passwords, TimeProvider timeProvider)
    : IRequestHandler<SignupCommand, Result<AuthUserResponse>>
{
    public async ValueTask<Result<AuthUserResponse>> Handle(SignupCommand request, CancellationToken cancellationToken)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            Email = request.Email,
            Phone = request.Phone,
            Role = UserRole.User,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        user.PasswordHash = passwords.Hash(user, request.Password);
        if (!await users.TryAddAsync(user, cancellationToken))
        {
            return Error.Conflict("Users.Duplicate", "The email or username is already registered.");
        }

        return AuthUserResponse.FromUser(user);
    }
}
