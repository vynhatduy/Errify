using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Errify.Learning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261201000001_AddSessionModeAndCardContext")]
public partial class AddSessionModeAndCardContext : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "mode",
            schema: "learning",
            table: "learning_sessions",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "source_card_id",
            schema: "learning",
            table: "learning_sessions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "filter_error_pattern_code",
            schema: "learning",
            table: "learning_sessions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "filter_error_pattern_code",
            schema: "learning",
            table: "learning_sessions");

        migrationBuilder.DropColumn(
            name: "source_card_id",
            schema: "learning",
            table: "learning_sessions");

        migrationBuilder.DropColumn(
            name: "mode",
            schema: "learning",
            table: "learning_sessions");
    }
}
