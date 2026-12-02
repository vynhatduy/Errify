using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.Dictation.Infrastructure.Persistence.Migrations;

[DbContext(typeof(DictationDbContext))]
[Migration("20261202000001_InitialDictation")]
public sealed class InitialDictation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "dictation");

        migrationBuilder.CreateTable(
            name: "dictation_packs",
            schema: "dictation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                content_level = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dictation_packs", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "dictation_items",
            schema: "dictation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                pack_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_index = table.Column<int>(type: "integer", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                transcript = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                audio_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                audio_storage_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                audio_size_bytes = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dictation_items", x => x.id);
                table.ForeignKey(
                    name: "FK_dictation_items_dictation_packs_pack_id",
                    column: x => x.pack_id,
                    principalSchema: "dictation",
                    principalTable: "dictation_packs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "dictation_attempts",
            schema: "dictation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                dictation_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                submitted_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                accuracy_percent = table.Column<int>(type: "integer", nullable: false),
                matched_words = table.Column<int>(type: "integer", nullable: false),
                total_expected_words = table.Column<int>(type: "integer", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dictation_attempts", x => x.id);
                table.ForeignKey(
                    name: "FK_dictation_attempts_dictation_items_dictation_item_id",
                    column: x => x.dictation_item_id,
                    principalSchema: "dictation",
                    principalTable: "dictation_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_dictation_packs_published_created",
            schema: "dictation",
            table: "dictation_packs",
            columns: new[] { "is_published", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_dictation_items_pack_order",
            schema: "dictation",
            table: "dictation_items",
            columns: new[] { "pack_id", "order_index" });

        migrationBuilder.CreateIndex(
            name: "ix_dictation_attempts_user_item",
            schema: "dictation",
            table: "dictation_attempts",
            columns: new[] { "user_id", "dictation_item_id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "dictation_attempts",
            schema: "dictation");

        migrationBuilder.DropTable(
            name: "dictation_items",
            schema: "dictation");

        migrationBuilder.DropTable(
            name: "dictation_packs",
            schema: "dictation");
    }
}
