using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
[Migration("20261128000003_AddSampleSeedImports")]
public sealed class AddSampleSeedImports : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "sample_seed_imports",
            schema: QuestionBankDbContext.Schema,
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                seed_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                imported_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                imported_by_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                imported_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                question_count = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sample_seed_imports", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_sample_seed_imports_seed_key",
            schema: QuestionBankDbContext.Schema,
            table: "sample_seed_imports",
            column: "seed_key",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "sample_seed_imports",
            schema: QuestionBankDbContext.Schema);
    }
}
