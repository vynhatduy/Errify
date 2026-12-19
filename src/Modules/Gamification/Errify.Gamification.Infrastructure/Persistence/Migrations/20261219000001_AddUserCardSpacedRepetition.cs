using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Errify.Gamification.Infrastructure.Persistence.Migrations;

[DbContext(typeof(GamificationDbContext))]
[Migration("20261219000001_AddUserCardSpacedRepetition")]
public partial class AddUserCardSpacedRepetition : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "next_review_at_utc",
            schema: "gamification",
            table: "user_cards",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "review_interval_days",
            schema: "gamification",
            table: "user_cards",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "review_count",
            schema: "gamification",
            table: "user_cards",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_reviewed_at_utc",
            schema: "gamification",
            table: "user_cards",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "last_remembered",
            schema: "gamification",
            table: "user_cards",
            type: "boolean",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "last_remembered",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "last_reviewed_at_utc",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "review_count",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "review_interval_days",
            schema: "gamification",
            table: "user_cards");

        migrationBuilder.DropColumn(
            name: "next_review_at_utc",
            schema: "gamification",
            table: "user_cards");
    }
}
