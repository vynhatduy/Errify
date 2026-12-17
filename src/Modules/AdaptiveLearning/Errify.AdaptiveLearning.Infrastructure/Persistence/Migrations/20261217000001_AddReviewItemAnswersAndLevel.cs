using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AdaptiveLearningDbContext))]
[Migration("20261217000001_AddReviewItemAnswersAndLevel")]
public sealed class AddReviewItemAnswersAndLevel : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "content_level",
            schema: "adaptive_learning",
            table: "daily_review_queues",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "submitted_option_id",
            schema: "adaptive_learning",
            table: "review_items",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_correct",
            schema: "adaptive_learning",
            table: "review_items",
            type: "boolean",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "answered_at_utc",
            schema: "adaptive_learning",
            table: "review_items",
            type: "timestamp with time zone",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "content_level",
            schema: "adaptive_learning",
            table: "daily_review_queues");

        migrationBuilder.DropColumn(
            name: "submitted_option_id",
            schema: "adaptive_learning",
            table: "review_items");

        migrationBuilder.DropColumn(
            name: "is_correct",
            schema: "adaptive_learning",
            table: "review_items");

        migrationBuilder.DropColumn(
            name: "answered_at_utc",
            schema: "adaptive_learning",
            table: "review_items");
    }
}
