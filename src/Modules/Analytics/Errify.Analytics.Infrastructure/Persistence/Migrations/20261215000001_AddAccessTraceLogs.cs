using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Analytics.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AnalyticsDbContext))]
[Migration("20261215000001_AddAccessTraceLogs")]
public sealed class AddAccessTraceLogs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "analytics");

        migrationBuilder.CreateTable(
            name: "access_trace_logs",
            schema: "analytics",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visitor_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                user_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                is_authenticated = table.Column<bool>(type: "boolean", nullable: false),
                ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                browser = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                operating_system = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                device_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_access_trace_logs", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_analytics_access_trace_logs_occurred_at",
            schema: "analytics",
            table: "access_trace_logs",
            column: "occurred_at_utc");

        migrationBuilder.CreateIndex(
            name: "ix_analytics_access_trace_logs_ip",
            schema: "analytics",
            table: "access_trace_logs",
            column: "ip_address");

        migrationBuilder.CreateIndex(
            name: "ix_analytics_access_trace_logs_user_id",
            schema: "analytics",
            table: "access_trace_logs",
            column: "user_id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "access_trace_logs",
            schema: "analytics");
    }
}
