namespace NovaKart.Application.Dtos.Users;

public sealed record AccessTokenResponse(string AccessToken, string TokenType, int ExpiresIn);
