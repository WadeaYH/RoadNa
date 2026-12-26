using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class ThingChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "unit",
                table: "volunteer_thing",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "volunteer_thing_check",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    offer_id = table.Column<int>(type: "int", nullable: false),
                    asked_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    explanation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    chosen_unit = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    tries = table.Column<short>(type: "smallint", nullable: false),
                    next_try_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    finished_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    result = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    unit = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    other_unit = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    shows = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    model = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_thing_check", x => x.id);
                    table.CheckConstraint("CK_volunteer_thing_check_finished", "([finished_at] IS NULL AND [result] IS NULL) OR ([finished_at] IS NOT NULL AND [result] IS NOT NULL)");
                    table.CheckConstraint("CK_volunteer_thing_check_result", "[result] IN ('approved','fix','question','refused','stopped')");
                    table.ForeignKey(
                        name: "FK_volunteer_thing_check_offer_id",
                        column: x => x.offer_id,
                        principalTable: "volunteer_thing",
                        principalColumn: "offer_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_thing_problem",
                columns: table => new
                {
                    check_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_thing_problem", x => new { x.check_id, x.kind });
                    table.ForeignKey(
                        name: "FK_volunteer_thing_problem_check_id",
                        column: x => x.check_id,
                        principalTable: "volunteer_thing_check",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_thing_unit",
                table: "volunteer_thing",
                sql: "[unit] IN ('piece','set','box','bag','roll','sheet','kg','tonne','litre','metre','square_metre','cubic_metre')");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_thing_check_offer_id",
                table: "volunteer_thing_check",
                column: "offer_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_thing_check_waiting",
                table: "volunteer_thing_check",
                column: "asked_at",
                filter: "[finished_at] IS NULL");

            // Things that were sent before the check existed still wait for one.
            migrationBuilder.Sql("INSERT INTO [volunteer_thing_check] ([offer_id], [asked_at], [tries]) SELECT t.[offer_id], SYSUTCDATETIME(), 0 FROM [volunteer_thing] t JOIN [volunteer_offer] o ON o.[id] = t.[offer_id] WHERE o.[status] = 'checking'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "volunteer_thing_problem");

            migrationBuilder.DropTable(
                name: "volunteer_thing_check");

            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_thing_unit",
                table: "volunteer_thing");

            migrationBuilder.DropColumn(
                name: "unit",
                table: "volunteer_thing");
        }
    }
}
