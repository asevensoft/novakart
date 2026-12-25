using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NovaKart.Domain.Enums;
using NovaKart.Infraestructure;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace NovaKart.WebApi.IntegrationTests;

public sealed class UserMigrationTests
{
    private const string BeforeRoleMigration = "20261123043952_FixProductImageRelationship";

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

        await migrator.MigrateAsync(BeforeRoleMigration);
        Assert.Equal("Customer", await ReadRoleAsync(db, userId));
        Assert.Equal("Admin", await ReadRoleAsync(db, adminId));
        Assert.Equal(userId, await db.Database.SqlQuery<Guid>($"""
            SELECT "UserId" AS "Value" FROM "Carts" WHERE "Id" = {cartId}
            """).SingleAsync());

        await migrator.MigrateAsync();
        Assert.Equal("User", await ReadRoleAsync(db, userId));
        Assert.Equal(2, await db.Users.CountAsync());
    }

    [Fact]
    public async Task EmailMigration_ExistingCaseVariants_FailsClearlyWithoutDeletingAccounts()
    {
        await using var container = new PostgreSqlBuilder("postgres:15-alpine").Build();
        await container.StartAsync();
        await using var db = CreateDb(container.GetConnectionString());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeRoleMigration);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await InsertUserAsync(db, firstId, "first", "ALEX@example.com", "Customer");
        await InsertUserAsync(db, secondId, "second", "alex@example.com", "Customer");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("case-insensitive duplicate emails exist", exception.MessageText);
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM \"Users\"").SingleAsync());
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Users" SET "Email" = 'alex-second@example.com' WHERE "Id" = {secondId}
            """);
        await migrator.MigrateAsync();
        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Equal("User", await ReadRoleAsync(db, firstId));
    }

    private static ApplicationDbContext CreateDb(string connectionString) => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options);

    private static Task InsertUserAsync(ApplicationDbContext db, Guid id, string username, string email, string role) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Users" ("Id", "Username", "Email", "Role", "PasswordHash", "CreatedAt")
            VALUES ({id}, {username}, {email}, {role}, 'unchanged-hash', {DateTime.UtcNow})
            """);

    private static Task<string> ReadRoleAsync(ApplicationDbContext db, Guid userId) =>
        db.Database.SqlQuery<string>($"""
            SELECT "Role" AS "Value" FROM "Users" WHERE "Id" = {userId}
            """).SingleAsync();
}
