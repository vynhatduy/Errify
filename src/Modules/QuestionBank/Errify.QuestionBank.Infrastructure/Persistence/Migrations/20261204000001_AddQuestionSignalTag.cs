using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
[Migration("20261204000001_AddQuestionSignalTag")]
public sealed class AddQuestionSignalTag : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "signal_tag",
            schema: "question_bank",
            table: "questions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_questions_signal_tag",
            schema: "question_bank",
            table: "questions",
            column: "signal_tag");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_questions_signal_tag",
            schema: "question_bank",
            table: "questions");

        migrationBuilder.DropColumn(
            name: "signal_tag",
            schema: "question_bank",
            table: "questions");
    }
}
