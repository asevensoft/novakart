using Microsoft.AspNetCore.Identity;
using NovaKart.Application.Common.Authentication;
using NovaKart.Domain.Entities;

namespace NovaKart.Infraestructure.Authentication;

public sealed class PasswordService(IPasswordHasher<User> hasher) : IPasswordService
{
    public string Hash(User user, string password) => hasher.HashPassword(user, password);

    public bool Verify(User user, string password, out bool needsRehash)
    {
        needsRehash = false;
        PasswordVerificationResult result;
        try
        {
            result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        }
        catch (FormatException)
        {
            return false;
        }

        needsRehash = result == PasswordVerificationResult.SuccessRehashNeeded;
        return result != PasswordVerificationResult.Failed;
    }
}
