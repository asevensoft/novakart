using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NovaKart.Domain.Enums;
using NovaKart.Infraestructure;
using NovaKart.Infraestructure.Persistence.Repositories;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class UserMigrationTests
{
    private const string BeforeRoleMigration = "20261123043952_FixProductImageRelationship";
    private const string EmailIndexMigration = "20261224232228_AddCaseInsensitiveUserEmailIndex";

    [Fact]
    public async Task RoleMigration_UpgradeAndRollback_PreserveUsersAdminsAndCartRelationships()
    {
        await using var container = new PostgreSqlBuilder("postgres:15-alpine").Build();
        await container.StartAsync();
        await using var db = CreateDb(container.GetConnectionString());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeRoleMigration);
        var userId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var cartId = Guid.NewGuid();
        await InsertUserAsync(db, userId, "customer", "customer@example.com", "Customer");
        await InsertUserAsync(db, adminId, "admin", "admin@example.com", "Admin");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Carts" ("Id", "UserId", "UpdatedAt") VALUES ({cartId}, {userId}, {DateTime.UtcNow})
            """);

        await migrator.MigrateAsync();
        var user = await db.Users.Include(x => x.Cart).AsNoTracking().SingleAsync(x => x.Id == userId);
        Assert.Equal(UserRole.User, user.Role);
        Assert.Equal("customer@example.com", user.Email);
        Assert.Equal("unchanged-hash", user.PasswordHash);
        Assert.Equal(cartId, user.Cart!.Id);
        Assert.Equal(UserRole.Admin, (await db.Users.AsNoTracking().SingleAsync(x => x.Id == adminId)).Role);
        Assert.Equal(1, await ReadRoleAsync<int>(db, userId));
        Assert.Equal(0, await ReadRoleAsync<int>(db, adminId));
        var checkViolation = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Users" SET "Role" = 2 WHERE "Id" = {userId}
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, checkViolation.SqlState);
        Assert.Equal("CK_Users_Role", checkViolation.ConstraintName);

        await migrator.MigrateAsync(EmailIndexMigration);
        Assert.Equal("User", await ReadRoleAsync<string>(db, userId));
        Assert.Equal("Admin", await ReadRoleAsync<string>(db, adminId));

        await migrator.MigrateAsync(BeforeRoleMigration);
        Assert.Equal("Customer", await ReadRoleAsync<string>(db, userId));
        Assert.Equal("Admin", await ReadRoleAsync<string>(db, adminId));
        Assert.Equal(userId, await db.Database.SqlQuery<Guid>($"""
            SELECT "UserId" AS "Value" FROM "Carts" WHERE "Id" = {cartId}
            """).SingleAsync());

        await migrator.MigrateAsync();
        Assert.Equal(1, await ReadRoleAsync<int>(db, userId));
        Assert.Equal(2, await db.Users.CountAsync());
    }

    [Fact]
    public async Task RoleMigration_UnsupportedRole_FailsAndCanBeRetriedWithLegacyRole()
    {
        await using var container = new PostgreSqlBuilder("postgres:15-alpine").Build();
        await container.StartAsync();
        await using var db = CreateDb(container.GetConnectionString());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(EmailIndexMigration);
        var userId = Guid.NewGuid();
        await InsertUserAsync(db, userId, "owner", "owner@example.com", "Owner");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("unsupported role names exist", exception.MessageText);
        Assert.Equal("Owner", await ReadRoleAsync<string>(db, userId));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Users" SET "Role" = 'Customer' WHERE "Id" = {userId}
            """);

        await migrator.MigrateAsync();
        Assert.Equal(1, await ReadRoleAsync<int>(db, userId));
    }

    [Fact]
    public async Task EmailMigration_RejectsExistingVariants_AndRollbackRestoresExactUniqueness()
    {
        await using var container = new PostgreSqlBuilder("postgres:15-alpine").Build();
        await container.StartAsync();
        await using var db = CreateDb(container.GetConnectionString());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeRoleMigration);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await InsertUserAsync(db, firstId, "first", "ALEX@example.com", "Customer");
        await InsertUserAsync(db, secondId, "second", " alex@example.com ", "Customer");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("case-insensitive duplicate emails exist", exception.MessageText);
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM \"Users\"").SingleAsync());
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Users" SET "Email" = 'alex-second@example.com' WHERE "Id" = {secondId}
            """);
        await migrator.MigrateAsync();
        Assert.Equal(2, await db.Users.CountAsync());
        var user = await new UsersRepository(db).GetByEmailAsync(" alex@example.com ", CancellationToken.None);
        Assert.NotNull(user);
        Assert.Equal(firstId, user.Id);
        Assert.Equal("ALEX@example.com", user.Email);
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'Users' AND column_name = 'NormalizedEmail'
            """).SingleAsync());

        await migrator.MigrateAsync(BeforeRoleMigration);
        await InsertUserAsync(db, Guid.NewGuid(), "variant", "alex@example.com", "Customer");
        var exactDuplicate = await Assert.ThrowsAsync<PostgresException>(() =>
            InsertUserAsync(db, Guid.NewGuid(), "duplicate", "ALEX@example.com", "Customer"));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, exactDuplicate.SqlState);
        Assert.Equal("IX_Users_Email", exactDuplicate.ConstraintName);
    }

    private static ApplicationDbContext CreateDb(string connectionString) => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options);

    private static Task InsertUserAsync(ApplicationDbContext db, Guid id, string username, string email, string role) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Users" ("Id", "Username", "Email", "Role", "PasswordHash", "CreatedAt")
            VALUES ({id}, {username}, {email}, {role}, 'unchanged-hash', {DateTime.UtcNow})
            """);

    private static Task<TRole> ReadRoleAsync<TRole>(ApplicationDbContext db, Guid userId) =>
        db.Database.SqlQuery<TRole>($"""
            SELECT "Role" AS "Value" FROM "Users" WHERE "Id" = {userId}
            """).SingleAsync();
}
