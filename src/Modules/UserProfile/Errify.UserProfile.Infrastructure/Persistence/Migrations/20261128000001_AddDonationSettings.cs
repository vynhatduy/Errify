using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.UserProfile.Infrastructure.Persistence.Migrations;

[DbContext(typeof(UserProfileDbContext))]
[Migration("20261128000001_AddDonationSettings")]
public sealed class AddDonationSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "user_profile");

        migrationBuilder.CreateTable(
            name: "donation_settings",
            schema: "user_profile",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                bank_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                account_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                account_holder = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                qr_image_url = table.Column<string>(type: "text", nullable: false),
                message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_donation_settings", x => x.id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "donation_settings", schema: "user_profile");
    }
}
