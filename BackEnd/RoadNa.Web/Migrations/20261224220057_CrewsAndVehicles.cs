using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class CrewsAndVehicles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "out_of_work_at",
                table: "vehicle",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "out_of_work_reason",
                table: "vehicle",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "closed_at",
                table: "team",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "closed_by",
                table: "team",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "crew_history",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    changed_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    changed_by = table.Column<int>(type: "int", nullable: false),
                    what = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    team_id = table.Column<int>(type: "int", nullable: true),
                    vehicle_id = table.Column<int>(type: "int", nullable: true),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    old_value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    new_value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crew_history", x => x.id);
                    table.ForeignKey(
                        name: "FK_crew_history_changed_by",
                        column: x => x.changed_by,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crew_history_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crew_history_team_id",
                        column: x => x.team_id,
                        principalTable: "team",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crew_history_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crew_history_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_team_closed_by",
                table: "team",
                column: "closed_by");

            migrationBuilder.CreateIndex(
                name: "IX_crew_history_changed_by",
                table: "crew_history",
                column: "changed_by");

            migrationBuilder.CreateIndex(
                name: "IX_crew_history_municipality_id",
                table: "crew_history",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_crew_history_team_id_changed_at",
                table: "crew_history",
                columns: new[] { "team_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_crew_history_user_id",
                table: "crew_history",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_crew_history_vehicle_id_changed_at",
                table: "crew_history",
                columns: new[] { "vehicle_id", "changed_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_team_closed_by",
                table: "team",
                column: "closed_by",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_team_closed_by",
                table: "team");

            migrationBuilder.DropTable(
                name: "crew_history");

            migrationBuilder.DropIndex(
                name: "IX_team_closed_by",
                table: "team");

            migrationBuilder.DropColumn(
                name: "out_of_work_at",
                table: "vehicle");

            migrationBuilder.DropColumn(
                name: "out_of_work_reason",
                table: "vehicle");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "team");

            migrationBuilder.DropColumn(
                name: "closed_by",
                table: "team");
        }
    }
}
