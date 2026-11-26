using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Learning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261126000001_InitialLearning")]
public sealed class InitialLearning : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "learning");

        migrationBuilder.CreateTable(
            name: "learning_sessions",
            schema: "learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                score = table.Column<int>(type: "integer", nullable: false),
                started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_learning_sessions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "session_questions",
            schema: "learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                question_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_index = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                submitted_answer_option_id = table.Column<Guid>(type: "uuid", nullable: true),
                answered_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_session_questions", x => x.id);
                table.ForeignKey(
                    name: "FK_session_questions_learning_sessions_session_id",
                    column: x => x.session_id,
                    principalSchema: "learning",
                    principalTable: "learning_sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_learning_sessions_user_id",
            schema: "learning",
            table: "learning_sessions",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ux_session_questions_session_order",
            schema: "learning",
            table: "session_questions",
            columns: new[] { "session_id", "order_index" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_session_questions_session_question",
            schema: "learning",
            table: "session_questions",
            columns: new[] { "session_id", "question_id" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "session_questions", schema: "learning");
        migrationBuilder.DropTable(name: "learning_sessions", schema: "learning");
    }
}
