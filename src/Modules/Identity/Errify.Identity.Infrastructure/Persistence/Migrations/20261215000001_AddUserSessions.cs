using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Identity.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IdentityDbContext))]
[Migration("20261215000001_AddUserSessions")]
public sealed class AddUserSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "identity");

        migrationBuilder.CreateTable(
            name: "identity_user_sessions",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                login_ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                last_ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                browser = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                operating_system = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                device_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revocation_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_identity_user_sessions", x => x.id);
                table.ForeignKey(
                    name: "FK_identity_user_sessions_identity_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "identity",
                    principalTable: "identity_users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_identity_user_sessions_user_last_seen",
            schema: "identity",
            table: "identity_user_sessions",
            columns: new[] { "user_id", "last_seen_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_user_sessions_expires_at",
            schema: "identity",
            table: "identity_user_sessions",
            column: "expires_at_utc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_user_sessions",
            schema: "identity");
    }
}
