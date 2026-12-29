using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class AiCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_card",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    report_id = table.Column<int>(type: "int", nullable: true),
                    team_id = table.Column<int>(type: "int", nullable: true),
                    photo_ids = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    asked_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    tries = table.Column<short>(type: "smallint", nullable: false),
                    next_try_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    finished_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    result = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    shows = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    photo_match = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    words_clear = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    photo_quality = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    danger = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    category_id = table.Column<int>(type: "int", nullable: true),
                    priority = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    advice = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    explanation = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    confidence = table.Column<byte>(type: "tinyint", nullable: true),
                    model = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    outside = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_card", x => x.id);
                    table.CheckConstraint("CK_ai_card_about", "[report_id] IS NOT NULL OR [team_id] IS NOT NULL");
                    table.CheckConstraint("CK_ai_card_advice", "[advice] IN ('accept','photo','look','send_back')");
                    table.CheckConstraint("CK_ai_card_confidence", "[confidence] <= 100");
                    table.CheckConstraint("CK_ai_card_finished", "([finished_at] IS NULL AND [result] IS NULL) OR ([finished_at] IS NOT NULL AND [result] IS NOT NULL)");
                    table.CheckConstraint("CK_ai_card_kind", "[kind] IN ('report','repair','crew')");
                    table.CheckConstraint("CK_ai_card_priority", "[priority] IN ('low','medium','high','critical')");
                    table.CheckConstraint("CK_ai_card_result", "[result] IN ('done','failed','stopped')");
                    table.ForeignKey(
                        name: "FK_ai_card_category_id",
                        column: x => x.category_id,
                        principalTable: "category",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_card_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_card_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_card_team_id",
                        column: x => x.team_id,
                        principalTable: "team",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_card_category_id",
                table: "ai_card",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_card_municipality_id",
                table: "ai_card",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_card_report_id",
                table: "ai_card",
                columns: new[] { "report_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_card_team_id",
                table: "ai_card",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_card_waiting",
                table: "ai_card",
                column: "asked_at",
                filter: "[finished_at] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_card");
        }
    }
}
