using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Errify.Gamification.Infrastructure.Persistence.Migrations;

[DbContext(typeof(GamificationDbContext))]
[Migration("20261201000001_AddKnowledgeCardsAndQuantity")]
public partial class AddKnowledgeCardsAndQuantity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "related_error_pattern_code",
            schema: "gamification",
            table: "card_definitions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "knowledge_summary",
            schema: "gamification",
            table: "card_definitions",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "example_incorrect",
            schema: "gamification",
            table: "card_definitions",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "example_correct",
            schema: "gamification",
            table: "card_definitions",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "study_tip_vi",
            schema: "gamification",
            table: "card_definitions",
            type: "character varying(400)",
            maxLength: 400,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "quantity",
            schema: "gamification",
            table: "user_cards",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_awarded_at_utc",
            schema: "gamification",
            table: "user_cards",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "NOW()");

        migrationBuilder.Sql(
            "UPDATE gamification.user_cards SET last_awarded_at_utc = awarded_at_utc;");

        migrationBuilder.CreateIndex(
            name: "ix_card_definitions_related_error_pattern_code",
            schema: "gamification",
            table: "card_definitions",
            column: "related_error_pattern_code");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_card_definitions_related_error_pattern_code",
            schema: "gamification",
            table: "card_definitions");

        migrationBuilder.DropColumn(
            name: "last_awarded_at_utc",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "quantity",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "study_tip_vi",
            schema: "gamification",
            table: "card_definitions");

        migrationBuilder.DropColumn(
            name: "example_correct",
            schema: "gamification",
            table: "card_definitions");

        migrationBuilder.DropColumn(
            name: "example_incorrect",
            schema: "gamification",
            table: "card_definitions");

        migrationBuilder.DropColumn(
            name: "knowledge_summary",
            schema: "gamification",
            table: "card_definitions");

        migrationBuilder.DropColumn(
            name: "related_error_pattern_code",
            schema: "gamification",
            table: "card_definitions");
    }
}
