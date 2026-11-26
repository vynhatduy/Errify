using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
[Migration("20261126000001_InitialQuestionBank")]
public sealed class InitialQuestionBank : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "question_bank");

        migrationBuilder.CreateTable(
            name: "questions",
            schema: "question_bank",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                content_level = table.Column<int>(type: "integer", nullable: false),
                explanation_vi = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                source = table.Column<int>(type: "integer", nullable: false),
                external_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_questions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "answer_options",
            schema: "question_bank",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                is_correct = table.Column<bool>(type: "boolean", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                question_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_answer_options", x => x.id);
                table.ForeignKey(
                    name: "FK_answer_options_questions_question_id",
                    column: x => x.question_id,
                    principalSchema: "question_bank",
                    principalTable: "questions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "question_error_patterns",
            schema: "question_bank",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                error_pattern_code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                question_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_question_error_patterns", x => x.id);
                table.ForeignKey(
                    name: "FK_question_error_patterns_questions_question_id",
                    column: x => x.question_id,
                    principalSchema: "question_bank",
                    principalTable: "questions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_questions_external_key",
            schema: "question_bank",
            table: "questions",
            column: "external_key",
            unique: true,
            filter: "external_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_answer_options_question_id",
            schema: "question_bank",
            table: "answer_options",
            column: "question_id");

        migrationBuilder.CreateIndex(
            name: "IX_question_error_patterns_question_id_error_pattern_code",
            schema: "question_bank",
            table: "question_error_patterns",
            columns: new[] { "question_id", "error_pattern_code" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "answer_options", schema: "question_bank");
        migrationBuilder.DropTable(name: "question_error_patterns", schema: "question_bank");
        migrationBuilder.DropTable(name: "questions", schema: "question_bank");
    }
}
