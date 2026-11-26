using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.UserProfile.Infrastructure.Persistence.Migrations;

[DbContext(typeof(UserProfileDbContext))]
[Migration("20261126000001_InitialUserProfile")]
public sealed class InitialUserProfile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "user_profile");

        migrationBuilder.CreateTable(
            name: "user_profiles",
            schema: "user_profile",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ui_language = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                explanation_language = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                tone_mode = table.Column<int>(type: "integer", nullable: false),
                difficulty_preset = table.Column<int>(type: "integer", nullable: false),
                time_zone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                profile_public = table.Column<bool>(type: "boolean", nullable: false),
                show_favorite_mistakes = table.Column<bool>(type: "boolean", nullable: false),
                show_titles = table.Column<bool>(type: "boolean", nullable: false),
                leaderboard_opt_in = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_profiles", x => x.id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "user_profiles", schema: "user_profile");
    }
}
