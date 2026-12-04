using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Learning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261204000002_UpgradeReflexSessionItemsForReviewAndMetrics")]
public sealed class UpgradeReflexSessionItemsForReviewAndMetrics : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_reflex_session_items_session_question",
            schema: "learning",
            table: "reflex_session_items");

        migrationBuilder.AddColumn<string>(
            name: "phase",
            schema: "learning",
            table: "reflex_session_items",
            type: "character varying(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "BlockedPast");

        migrationBuilder.AddColumn<string>(
            name: "base_verb",
            schema: "learning",
            table: "reflex_session_items",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<bool>(
            name: "is_review_item",
            schema: "learning",
            table: "reflex_session_items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "response_time_ms",
            schema: "learning",
            table: "reflex_session_items",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "prompt_sentence",
            schema: "learning",
            table: "reflex_session_items",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "recorded_correct_answer",
            schema: "learning",
            table: "reflex_session_items",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "recorded_rule_vi",
            schema: "learning",
            table: "reflex_session_items",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ux_reflex_session_items_session_question_review",
            schema: "learning",
            table: "reflex_session_items",
            columns: ["session_id", "question_id", "is_review_item"],
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_reflex_session_items_session_question_review",
            schema: "learning",
            table: "reflex_session_items");

        migrationBuilder.DropColumn(name: "phase", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "base_verb", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "is_review_item", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "response_time_ms", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "prompt_sentence", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "recorded_correct_answer", schema: "learning", table: "reflex_session_items");
        migrationBuilder.DropColumn(name: "recorded_rule_vi", schema: "learning", table: "reflex_session_items");

        migrationBuilder.CreateIndex(
            name: "ux_reflex_session_items_session_question",
            schema: "learning",
            table: "reflex_session_items",
            columns: ["session_id", "question_id"],
            unique: true);
    }
}
