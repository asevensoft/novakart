using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Dtos.Users;

namespace NovaKart.Application.Features.Authentication.Signin;

public sealed record SigninCommand(string Email, string Password) : IRequest<Result<AccessTokenResponse>>;
