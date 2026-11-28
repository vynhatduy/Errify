using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
[Migration("20261128000002_AddQuestionContributionApproval")]
public sealed class AddQuestionContributionApproval : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "approval_status",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "integer",
            nullable: false,
            defaultValue: 2);

        migrationBuilder.AddColumn<Guid>(
            name: "contributed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "contributed_by_name",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "character varying(150)",
            maxLength: 150,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "reviewed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "reviewed_at_utc",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "rejection_reason",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_questions_approval_status",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            column: "approval_status");

        migrationBuilder.CreateIndex(
            name: "IX_questions_contributed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions",
            column: "contributed_by_user_id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_questions_approval_status",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropIndex(
            name: "IX_questions_contributed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "approval_status",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "contributed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "contributed_by_name",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "reviewed_by_user_id",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "reviewed_at_utc",
            schema: QuestionBankDbContext.Schema,
            table: "questions");

        migrationBuilder.DropColumn(
            name: "rejection_reason",
            schema: QuestionBankDbContext.Schema,
            table: "questions");
    }
}
