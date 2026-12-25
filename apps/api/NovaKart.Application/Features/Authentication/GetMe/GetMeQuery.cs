using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Dtos.Users;

namespace NovaKart.Application.Features.Authentication.GetMe;

public sealed record GetMeQuery(Guid UserId) : IRequest<Result<AuthUserResponse>>;
