using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Identity.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IdentityDbContext))]
[Migration("20261128000002_AddUserPersonalInfo")]
public sealed class AddUserPersonalInfo : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "display_name",
            schema: IdentityDbContext.Schema,
            table: "identity_users",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "bio",
            schema: IdentityDbContext.Schema,
            table: "identity_users",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "phone_number",
            schema: IdentityDbContext.Schema,
            table: "identity_users",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "display_name",
            schema: IdentityDbContext.Schema,
            table: "identity_users");

        migrationBuilder.DropColumn(
            name: "bio",
            schema: IdentityDbContext.Schema,
            table: "identity_users");

        migrationBuilder.DropColumn(
            name: "phone_number",
            schema: IdentityDbContext.Schema,
            table: "identity_users");
    }
}
