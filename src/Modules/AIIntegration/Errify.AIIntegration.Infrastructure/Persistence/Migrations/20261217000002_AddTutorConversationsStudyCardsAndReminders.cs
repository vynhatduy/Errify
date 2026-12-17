using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.AIIntegration.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AiIntegrationDbContext))]
[Migration("20261217000002_AddTutorConversationsStudyCardsAndReminders")]
public sealed class AddTutorConversationsStudyCardsAndReminders : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tutor_conversations",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: true),
                question_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tutor_conversations", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "tutor_messages",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tutor_messages", x => x.id);
                table.ForeignKey(
                    name: "FK_tutor_messages_tutor_conversations_conversation_id",
                    column: x => x.conversation_id,
                    principalSchema: "ai_integration",
                    principalTable: "tutor_conversations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_study_cards",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                front_content = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                back_explanation = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                example_sentence = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                error_pattern_code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                source_conversation_id = table.Column<Guid>(type: "uuid", nullable: true),
                interval_days = table.Column<int>(type: "integer", nullable: false),
                repetition_count = table.Column<int>(type: "integer", nullable: false),
                next_review_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_study_cards", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "user_tutor_reminder_preferences",
            schema: "ai_integration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                reminder_time_local = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                last_completed_plan_date = table.Column<DateOnly>(type: "date", nullable: true),
                completed_plan_days = table.Column<int>(type: "integer", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_tutor_reminder_preferences", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tutor_conversations_user_id_updated_at_utc",
            schema: "ai_integration",
            table: "tutor_conversations",
            columns: new[] { "user_id", "updated_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_tutor_messages_conversation_id_created_at_utc",
            schema: "ai_integration",
            table: "tutor_messages",
            columns: new[] { "conversation_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_user_study_cards_user_id_next_review_at_utc",
            schema: "ai_integration",
            table: "user_study_cards",
            columns: new[] { "user_id", "next_review_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_user_tutor_reminder_preferences_user_id",
            schema: "ai_integration",
            table: "user_tutor_reminder_preferences",
            column: "user_id",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "tutor_messages", schema: "ai_integration");
        migrationBuilder.DropTable(name: "tutor_conversations", schema: "ai_integration");
        migrationBuilder.DropTable(name: "user_study_cards", schema: "ai_integration");
        migrationBuilder.DropTable(name: "user_tutor_reminder_preferences", schema: "ai_integration");
    }
}
