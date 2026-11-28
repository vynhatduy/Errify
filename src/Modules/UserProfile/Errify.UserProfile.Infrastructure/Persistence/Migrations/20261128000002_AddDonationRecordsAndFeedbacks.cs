using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.UserProfile.Infrastructure.Persistence.Migrations;

[DbContext(typeof(UserProfileDbContext))]
[Migration("20261128000002_AddDonationRecordsAndFeedbacks")]
public sealed class AddDonationRecordsAndFeedbacks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "donation_records",
            schema: UserProfileDbContext.Schema,
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                donor_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                normalized_donor_key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                total_amount_vnd = table.Column<long>(type: "bigint", nullable: false),
                donation_count = table.Column<int>(type: "integer", nullable: false),
                last_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                last_donated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_donation_records", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_donation_records_normalized_donor_key",
            schema: UserProfileDbContext.Schema,
            table: "donation_records",
            column: "normalized_donor_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_donation_records_total_amount_vnd",
            schema: UserProfileDbContext.Schema,
            table: "donation_records",
            column: "total_amount_vnd");

        migrationBuilder.CreateTable(
            name: "user_feedbacks",
            schema: UserProfileDbContext.Schema,
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                user_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                category = table.Column<int>(type: "integer", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                admin_reply = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                handled_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                handled_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_feedbacks", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_user_feedbacks_user_id",
            schema: UserProfileDbContext.Schema,
            table: "user_feedbacks",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "IX_user_feedbacks_status",
            schema: UserProfileDbContext.Schema,
            table: "user_feedbacks",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_user_feedbacks_created_at_utc",
            schema: UserProfileDbContext.Schema,
            table: "user_feedbacks",
            column: "created_at_utc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "donation_records",
            schema: UserProfileDbContext.Schema);

        migrationBuilder.DropTable(
            name: "user_feedbacks",
            schema: UserProfileDbContext.Schema);
    }
}
