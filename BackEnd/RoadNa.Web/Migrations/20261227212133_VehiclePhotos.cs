using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// Test notes 5. New: the table of vehicle photos, 1 to 4 of the vehicle and one of its plate. Nothing that is saved changes: a vehicle from before simply has none.
    /// Going back drops the table: the files stay in the folder "vehicles" of the uploads, but nobody knows any more which vehicle they show. Make a backup first.
    /// </summary>
    public partial class VehiclePhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vehicle_photo",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    vehicle_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    file_key = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    added_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    added_by = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_photo", x => x.id);
                    table.CheckConstraint("CK_vehicle_photo_kind", "[kind] IN ('vehicle','plate')");
                    table.ForeignKey(
                        name: "FK_vehicle_photo_added_by",
                        column: x => x.added_by,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_photo_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_photo_added_by",
                table: "vehicle_photo",
                column: "added_by");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_photo_vehicle_id",
                table: "vehicle_photo",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "UX_vehicle_photo_one_plate",
                table: "vehicle_photo",
                column: "vehicle_id",
                unique: true,
                filter: "[kind] = 'plate'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vehicle_photo");
        }
    }
}
