using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace NovaKart.Infraestructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261224000100_RenameCustomerRoleToUser")]
public sealed class RenameCustomerRoleToUser : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'User' WHERE \"Role\" = 'Customer';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'Customer' WHERE \"Role\" = 'User';");
    }
}
