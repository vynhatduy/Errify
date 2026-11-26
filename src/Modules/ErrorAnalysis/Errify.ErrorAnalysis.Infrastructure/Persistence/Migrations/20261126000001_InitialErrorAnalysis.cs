using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.ErrorAnalysis.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ErrorAnalysisDbContext))]
[Migration("20261126000001_InitialErrorAnalysis")]
public sealed class InitialErrorAnalysis : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "error_analysis");

        migrationBuilder.CreateTable(
            name: "user_error_records",
            schema: "error_analysis",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                error_pattern_code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                failed_count = table.Column<int>(type: "integer", nullable: false),
                last_failed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_error_records", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_user_error_records_user_failed_count",
            schema: "error_analysis",
            table: "user_error_records",
            columns: new[] { "user_id", "failed_count" });

        migrationBuilder.CreateIndex(
            name: "ux_user_error_records_user_pattern",
            schema: "error_analysis",
            table: "user_error_records",
            columns: new[] { "user_id", "error_pattern_code" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "user_error_records", schema: "error_analysis");
    }
}
