using Microsoft.EntityFrameworkCore;
using NovaKart.Domain.Entities;
using NovaKart.Domain.Interfaces;
using Npgsql;

namespace NovaKart.Infraestructure.Persistence.Repositories;

public sealed class UsersRepository(ApplicationDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        db.Users.FromSql($"""
            SELECT * FROM "Users" WHERE lower(btrim("Email")) = lower(btrim({email}))
            """).SingleOrDefaultAsync(cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public async Task<bool> TryAddAsync(User user, CancellationToken cancellationToken)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Users_Email_CaseInsensitive" or "IX_Users_Username" or "IX_Users_Email"
            })
        {
            db.Entry(user).State = EntityState.Detached;
            return false;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
