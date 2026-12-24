using NovaKart.Domain.Entities;

namespace NovaKart.Application.Common.Authentication;

public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User user, string password, out bool needsRehash);
}
