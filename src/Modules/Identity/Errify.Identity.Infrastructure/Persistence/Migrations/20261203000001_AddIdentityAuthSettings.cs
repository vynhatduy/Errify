using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Identity.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IdentityDbContext))]
[Migration("20261203000001_AddIdentityAuthSettings")]
public sealed class AddIdentityAuthSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "identity");

        migrationBuilder.CreateTable(
            name: "identity_auth_settings",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                require_email_verification = table.Column<bool>(type: "boolean", nullable: false),
                smtp_host = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                smtp_port = table.Column<int>(type: "integer", nullable: false),
                smtp_use_ssl = table.Column<bool>(type: "boolean", nullable: false),
                smtp_username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                smtp_password_encrypted = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                smtp_from_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                smtp_from_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_identity_auth_settings", x => x.id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_auth_settings",
            schema: "identity");
    }
}
