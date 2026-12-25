using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaKart.Infraestructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StoreUserRoleAsInteger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Users" WHERE "Role" NOT IN ('Admin', 'User', 'Customer')) THEN
                        RAISE EXCEPTION 'Cannot convert user roles: unsupported role names exist. Correct these roles before retrying the migration.';
                    END IF;
                END $$;

                ALTER TABLE "Users" ALTER COLUMN "Role" TYPE integer
                    USING (CASE "Role" WHEN 'Admin' THEN 0 WHEN 'User' THEN 1 WHEN 'Customer' THEN 1 END);
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_Role",
                table: "Users",
                sql: "\"Role\" IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_Role",
                table: "Users");

            migrationBuilder.Sql("""
                ALTER TABLE "Users" ALTER COLUMN "Role" TYPE character varying(20)
                    USING (CASE "Role" WHEN 0 THEN 'Admin' WHEN 1 THEN 'User' END);
                """);
        }
    }
}
