using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.AIIntegration.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AiIntegrationDbContext))]
[Migration("20261129000001_AddAiUsageControls")]
public sealed class AddAiUsageControls : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ai_usage_policies",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                chat_input_price_per_million_usd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                chat_output_price_per_million_usd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                tts_price_per_million_chars_usd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                stt_price_per_minute_usd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                monthly_budget_usd = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                budget_enforcement = table.Column<int>(type: "integer", nullable: false),
                admins_exempt = table.Column<bool>(type: "boolean", nullable: false),
                tutor_max_calls = table.Column<int>(type: "integer", nullable: false),
                tutor_window_minutes = table.Column<int>(type: "integer", nullable: false),
                tts_max_calls = table.Column<int>(type: "integer", nullable: false),
                tts_window_minutes = table.Column<int>(type: "integer", nullable: false),
                stt_max_calls = table.Column<int>(type: "integer", nullable: false),
                stt_window_minutes = table.Column<int>(type: "integer", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ai_usage_policies", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "ai_user_limit_overrides",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                feature = table.Column<int>(type: "integer", nullable: false),
                max_calls = table.Column<int>(type: "integer", nullable: false),
                window_minutes = table.Column<int>(type: "integer", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ai_user_limit_overrides", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "ai_usage_logs",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                feature = table.Column<int>(type: "integer", nullable: false),
                model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                input_tokens = table.Column<long>(type: "bigint", nullable: false),
                output_tokens = table.Column<long>(type: "bigint", nullable: false),
                units = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                cost_usd = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                is_real_ai = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ai_usage_logs", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ai_user_limit_overrides_user_id_feature",
            schema: "ai_integration",
            table: "ai_user_limit_overrides",
            columns: new[] { "user_id", "feature" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ai_usage_logs_user_id_feature_created_at_utc",
            schema: "ai_integration",
            table: "ai_usage_logs",
            columns: new[] { "user_id", "feature", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_ai_usage_logs_created_at_utc",
            schema: "ai_integration",
            table: "ai_usage_logs",
            column: "created_at_utc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ai_usage_logs", schema: "ai_integration");
        migrationBuilder.DropTable(name: "ai_user_limit_overrides", schema: "ai_integration");
        migrationBuilder.DropTable(name: "ai_usage_policies", schema: "ai_integration");
    }
}
