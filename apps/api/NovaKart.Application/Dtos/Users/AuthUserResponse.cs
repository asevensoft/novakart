using NovaKart.Domain.Entities;

namespace NovaKart.Application.Dtos.Users;

public sealed record AuthUserResponse(
    Guid Id, string Username, string Email, string Role, string? Phone, DateTime CreatedAt)
{
    public static AuthUserResponse FromUser(User user) => new(
        user.Id, user.Username, user.Email, user.Role.ToString().ToLowerInvariant(), user.Phone, user.CreatedAt);
}
