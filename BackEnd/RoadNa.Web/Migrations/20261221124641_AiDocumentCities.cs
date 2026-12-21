using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// A document can now belong to several cities: ai_document.municipality_id (one city, null = every city) becomes the
    /// ai_document_municipality table (no rows = every city). The city each document already had is copied over first, so nothing is lost.
    /// </summary>
    public partial class AiDocumentCities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_document_municipality",
                columns: table => new
                {
                    document_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_document_municipality", x => new { x.document_id, x.municipality_id });
                    table.ForeignKey(
                        name: "FK_ai_document_municipality_document_id",
                        column: x => x.document_id,
                        principalTable: "ai_document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_document_municipality_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_document_municipality_municipality_id",
                table: "ai_document_municipality",
                column: "municipality_id");

            // Keep each document's city before the old column goes. A document with no city stays "every city" (no rows).
            migrationBuilder.Sql(
                "INSERT INTO ai_document_municipality (document_id, municipality_id) " +
                "SELECT id, municipality_id FROM ai_document WHERE municipality_id IS NOT NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_ai_document_municipality_id",
                table: "ai_document");

            migrationBuilder.DropIndex(
                name: "IX_ai_document_municipality_id",
                table: "ai_document");

            migrationBuilder.DropColumn(
                name: "municipality_id",
                table: "ai_document");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "municipality_id",
                table: "ai_document",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_document_municipality_id",
                table: "ai_document",
                column: "municipality_id");

            migrationBuilder.AddForeignKey(
                name: "FK_ai_document_municipality_id",
                table: "ai_document",
                column: "municipality_id",
                principalTable: "municipality",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The old column holds one city: a document with several keeps its first one (by id).
            migrationBuilder.Sql(
                "UPDATE d SET municipality_id = c.municipality_id FROM ai_document d " +
                "CROSS APPLY (SELECT MIN(municipality_id) AS municipality_id FROM ai_document_municipality WHERE document_id = d.id) c;");

            migrationBuilder.DropTable(
                name: "ai_document_municipality");
        }
    }
}
