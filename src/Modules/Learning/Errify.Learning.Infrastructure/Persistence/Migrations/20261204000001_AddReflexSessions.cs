using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Learning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261204000001_AddReflexSessions")]
public sealed class AddReflexSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "learning");

        migrationBuilder.CreateTable(
            name: "reflex_sessions",
            schema: "learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reflex_sessions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "reflex_session_items",
            schema: "learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                question_id = table.Column<Guid>(type: "uuid", nullable: false),
                signal_tag = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                cluster_index = table.Column<int>(type: "integer", nullable: false),
                order_index = table.Column<int>(type: "integer", nullable: false),
                attempt_count = table.Column<int>(type: "integer", nullable: false),
                first_attempt_correct = table.Column<bool>(type: "boolean", nullable: true),
                first_attempt_failure_recorded = table.Column<bool>(type: "boolean", nullable: false),
                is_passed = table.Column<bool>(type: "boolean", nullable: false),
                passed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reflex_session_items", x => x.id);
                table.ForeignKey(
                    name: "FK_reflex_session_items_reflex_sessions_session_id",
                    column: x => x.session_id,
                    principalSchema: "learning",
                    principalTable: "reflex_sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_reflex_sessions_user_id",
            schema: "learning",
            table: "reflex_sessions",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ux_reflex_session_items_session_order",
            schema: "learning",
            table: "reflex_session_items",
            columns: new[] { "session_id", "order_index" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_reflex_session_items_session_question",
            schema: "learning",
            table: "reflex_session_items",
            columns: new[] { "session_id", "question_id" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "reflex_session_items",
            schema: "learning");

        migrationBuilder.DropTable(
            name: "reflex_sessions",
            schema: "learning");
    }
}
