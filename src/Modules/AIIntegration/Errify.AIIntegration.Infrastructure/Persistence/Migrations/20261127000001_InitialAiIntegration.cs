using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.AIIntegration.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AiIntegrationDbContext))]
[Migration("20261127000001_InitialAiIntegration")]
public sealed class InitialAiIntegration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "ai_integration");

        migrationBuilder.CreateTable(
            name: "ai_provider_configurations",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                use_real_ai = table.Column<bool>(type: "boolean", nullable: false),
                provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                base_url = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                encrypted_api_key = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                api_key_hint = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                chat_model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                tts_model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                stt_model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                default_voice = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ai_provider_configurations", x => x.id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ai_provider_configurations",
            schema: "ai_integration");
    }
}
