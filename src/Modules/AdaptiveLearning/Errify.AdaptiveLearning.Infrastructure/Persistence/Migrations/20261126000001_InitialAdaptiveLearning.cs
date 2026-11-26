using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AdaptiveLearningDbContext))]
[Migration("20261126000001_InitialAdaptiveLearning")]
public sealed class InitialAdaptiveLearning : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "adaptive_learning");

        migrationBuilder.CreateTable(
            name: "daily_review_queues",
            schema: "adaptive_learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                review_date = table.Column<DateOnly>(type: "date", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_daily_review_queues", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "review_items",
            schema: "adaptive_learning",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                queue_id = table.Column<Guid>(type: "uuid", nullable: false),
                error_pattern_code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                question_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_index = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_review_items", x => x.id);
                table.ForeignKey(
                    name: "FK_review_items_daily_review_queues_queue_id",
                    column: x => x.queue_id,
                    principalSchema: "adaptive_learning",
                    principalTable: "daily_review_queues",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_daily_review_queues_user_date",
            schema: "adaptive_learning",
            table: "daily_review_queues",
            columns: new[] { "user_id", "review_date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_review_items_queue_order",
            schema: "adaptive_learning",
            table: "review_items",
            columns: new[] { "queue_id", "order_index" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_review_items_queue_question",
            schema: "adaptive_learning",
            table: "review_items",
            columns: new[] { "queue_id", "question_id" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "review_items", schema: "adaptive_learning");
        migrationBuilder.DropTable(name: "daily_review_queues", schema: "adaptive_learning");
    }
}
