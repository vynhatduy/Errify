using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Gamification.Infrastructure.Persistence.Migrations;

[DbContext(typeof(GamificationDbContext))]
[Migration("20261128000001_AddCollectibleCards")]
public sealed class AddCollectibleCards : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "card_definitions",
            schema: GamificationDbContext.Schema,
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                category = table.Column<int>(type: "integer", nullable: false),
                rarity = table.Column<int>(type: "integer", nullable: false),
                icon_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                unlock_rule_type = table.Column<int>(type: "integer", nullable: false),
                unlock_threshold = table.Column<int>(type: "integer", nullable: false),
                unlock_hint = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                issued_count = table.Column<long>(type: "bigint", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_card_definitions", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ux_card_definitions_code",
            schema: GamificationDbContext.Schema,
            table: "card_definitions",
            column: "code",
            unique: true);

        migrationBuilder.CreateTable(
            name: "user_cards",
            schema: GamificationDbContext.Schema,
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                card_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                recipient_number = table.Column<long>(type: "bigint", nullable: false),
                awarded_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_cards", x => x.id);
                table.ForeignKey(
                    name: "FK_user_cards_card_definitions_card_definition_id",
                    column: x => x.card_definition_id,
                    principalSchema: GamificationDbContext.Schema,
                    principalTable: "card_definitions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_user_cards_user_card",
            schema: GamificationDbContext.Schema,
            table: "user_cards",
            columns: new[] { "user_id", "card_definition_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_user_cards_card_recipient",
            schema: GamificationDbContext.Schema,
            table: "user_cards",
            columns: new[] { "card_definition_id", "recipient_number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_user_cards_user_id",
            schema: GamificationDbContext.Schema,
            table: "user_cards",
            column: "user_id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "user_cards",
            schema: GamificationDbContext.Schema);

        migrationBuilder.DropTable(
            name: "card_definitions",
            schema: GamificationDbContext.Schema);
    }
}
