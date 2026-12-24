using System.Security.Claims;
using Mediator;
using NovaKart.Application.Common;
using NovaKart.Application.Features.Authentication.Signin;
using NovaKart.Application.Features.Authentication.GetMe;
using NovaKart.WebApi.Authentication;
using NovaKart.Application.Dtos.Users;
using NovaKart.Application.Features.Authentication.Signup;
using NovaKart.WebApi.Common;

namespace NovaKart.WebApi.Endpoints.v1.Authentication;

public static class AuthenticationEndpoints
{
    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Authentication");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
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

        group.MapPost("/signin", async (LoginRequest request, IMediator mediator, HttpContext context, CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(new SigninCommand(request.Email?.Trim()!, request.Password), cancellationToken);
            if (result.IsFailure && result.Error.Type == ErrorType.Unauthorized)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
            }

            return result.ToHttpResult();
        })
        .AllowAnonymous()
        .WithName("Signin")
        .Produces<AccessTokenResponse>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/me", async (ClaimsPrincipal principal, IMediator mediator, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId))
            {
                return Results.Challenge();
            }

            var result = await mediator.Send(new GetMeQuery(userId), cancellationToken);
            if (result.IsFailure)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
            }

            return result.ToHttpResult();
        })
        .RequireAuthorization(AuthenticationConfiguration.UserPolicy)
        .WithName("GetMe")
        .Produces<AuthUserResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        return app;
    }
}
