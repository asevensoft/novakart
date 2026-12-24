using Mediator;
using NovaKart.Application.Dtos.Users;
using NovaKart.Application.Features.Authentication.Signup;
using NovaKart.WebApi.Common;

namespace NovaKart.WebApi.Endpoints.v1.Authentication;

public static class AuthenticationEndpoints
{
    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Authentication");
        group.MapPost("/signup", async (RegisterUserRequest request, IMediator mediator, CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(new SignupCommand(
                request.Username?.Trim()!, request.Email?.Trim()!, request.Password, request.Phone), cancellationToken);
            return result.Match(
                user => Results.Json(user, statusCode: StatusCodes.Status201Created),
                error => error.ToProblemDetails());
        })
        .AllowAnonymous()
        .WithName("Signup")
        .Produces<AuthUserResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
