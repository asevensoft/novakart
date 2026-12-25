using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaKart.Infraestructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseInsensitiveUserEmailIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT lower(btrim("Email")) FROM "Users"
                        GROUP BY lower(btrim("Email")) HAVING count(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Cannot normalize user emails: case-insensitive duplicate emails exist. Resolve these accounts before retrying the migration.';
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_Users_Email_CaseInsensitive" ON "Users" (lower(btrim("Email")));
                """);

            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_Users_Email_CaseInsensitive",
                table: "Users");
        }
    }
}
