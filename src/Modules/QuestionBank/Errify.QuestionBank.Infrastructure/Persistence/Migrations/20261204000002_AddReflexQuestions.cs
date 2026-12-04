using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
[Migration("20261204000002_AddReflexQuestions")]
public sealed class AddReflexQuestions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "reflex_questions",
            schema: "question_bank",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sentence_template = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                base_verb = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                correct_answer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                signal_tag = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tense_group = table.Column<int>(type: "integer", nullable: false),
                rule_vi = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                is_irregular = table.Column<bool>(type: "boolean", nullable: false),
                external_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reflex_questions", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_reflex_questions_signal_tag",
            schema: "question_bank",
            table: "reflex_questions",
            column: "signal_tag");

        migrationBuilder.CreateIndex(
            name: "ix_reflex_questions_tense_group",
            schema: "question_bank",
            table: "reflex_questions",
            column: "tense_group");

        migrationBuilder.CreateIndex(
            name: "ux_reflex_questions_external_key",
            schema: "question_bank",
            table: "reflex_questions",
            column: "external_key",
            unique: true,
            filter: "external_key IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "reflex_questions",
            schema: "question_bank");
    }
}
