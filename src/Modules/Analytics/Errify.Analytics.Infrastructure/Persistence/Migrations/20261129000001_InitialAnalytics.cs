using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Analytics.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AnalyticsDbContext))]
[Migration("20261129000001_InitialAnalytics")]
public sealed class InitialAnalytics : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "analytics");

        migrationBuilder.CreateTable(
            name: "visitor_daily",
            schema: "analytics",
            columns: table => new
            {
                day = table.Column<DateOnly>(type: "date", nullable: false),
                visitor_id = table.Column<Guid>(type: "uuid", nullable: false),
                page_views = table.Column<int>(type: "integer", nullable: false),
                is_authenticated = table.Column<bool>(type: "boolean", nullable: false),
                first_seen_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_visitor_daily", x => new { x.day, x.visitor_id });
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "visitor_daily",
            schema: "analytics");
    }
}
