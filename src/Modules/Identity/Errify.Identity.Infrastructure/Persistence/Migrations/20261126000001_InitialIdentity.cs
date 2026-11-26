using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Identity.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IdentityDbContext))]
[Migration("20261126000001_InitialIdentity")]
public sealed class InitialIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "identity");

        migrationBuilder.CreateTable(
            name: "identity_users",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                normalized_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                password_hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                is_email_verified = table.Column<bool>(type: "boolean", nullable: false),
                failed_login_attempts = table.Column<int>(type: "integer", nullable: false),
                lockout_end_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_identity_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "identity_email_verification_tokens",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                used_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_identity_email_verification_tokens", x => x.id);
                table.ForeignKey(
                    name: "FK_identity_email_verification_tokens_identity_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "identity",
                    principalTable: "identity_users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "identity_refresh_tokens",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_family_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                replaced_by_token_id = table.Column<Guid>(type: "uuid", nullable: true),
                revocation_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_identity_refresh_tokens", x => x.id);
                table.ForeignKey(
                    name: "FK_identity_refresh_tokens_identity_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "identity",
                    principalTable: "identity_users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_identity_users_normalized_email",
            schema: "identity",
            table: "identity_users",
            column: "normalized_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_email_verification_tokens_user_token",
            schema: "identity",
            table: "identity_email_verification_tokens",
            columns: ["user_id", "token_hash"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_refresh_tokens_token_hash",
            schema: "identity",
            table: "identity_refresh_tokens",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_identity_refresh_tokens_token_family_id",
            schema: "identity",
            table: "identity_refresh_tokens",
            column: "token_family_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_refresh_tokens_user_id",
            schema: "identity",
            table: "identity_refresh_tokens",
            column: "user_id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "identity_email_verification_tokens", schema: "identity");
        migrationBuilder.DropTable(name: "identity_refresh_tokens", schema: "identity");
        migrationBuilder.DropTable(name: "identity_users", schema: "identity");
    }
}
