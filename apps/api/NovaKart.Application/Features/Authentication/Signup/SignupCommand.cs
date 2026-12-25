using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Dtos.Users;

namespace NovaKart.Application.Features.Authentication.Signup;

public sealed record SignupCommand(string Username, string Email, string Password, string? Phone)
    : IRequest<Result<AuthUserResponse>>;
