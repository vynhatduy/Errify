using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Gamification.Infrastructure.Persistence.Migrations;

[DbContext(typeof(GamificationDbContext))]
[Migration("20261126000001_InitialGamification")]
public sealed class InitialGamification : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "gamification");

        migrationBuilder.CreateTable(
            name: "gamification_profiles",
            schema: "gamification",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                total_xp = table.Column<int>(type: "integer", nullable: false),
                current_streak = table.Column<int>(type: "integer", nullable: false),
                highest_streak = table.Column<int>(type: "integer", nullable: false),
                last_active_date_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_gamification_profiles", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ux_gamification_profiles_user_id",
            schema: "gamification",
            table: "gamification_profiles",
            column: "user_id",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "gamification_profiles", schema: "gamification");
    }
}
