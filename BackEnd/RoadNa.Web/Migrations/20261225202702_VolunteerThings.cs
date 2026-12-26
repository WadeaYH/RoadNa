using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class VolunteerThings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer");

            migrationBuilder.CreateTable(
                name: "volunteer_thing",
                columns: table => new
                {
                    offer_id = table.Column<int>(type: "int", nullable: false),
                    type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    quantity = table.Column<int>(type: "int", nullable: false),
                    give = table.Column<bool>(type: "bit", nullable: false),
                    back_by = table.Column<DateOnly>(type: "date", nullable: true),
                    condition = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    delivery = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    with_driver = table.Column<bool>(type: "bit", nullable: true),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    returned_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_thing", x => x.offer_id);
                    table.CheckConstraint("CK_volunteer_thing_back", "([give] = 1 AND [back_by] IS NULL AND [returned_at] IS NULL) OR ([give] = 0 AND [back_by] IS NOT NULL)");
                    table.CheckConstraint("CK_volunteer_thing_condition", "[condition] IN ('new','good','used')");
                    table.CheckConstraint("CK_volunteer_thing_delivery", "[delivery] IN ('bring','collect')");
                    table.CheckConstraint("CK_volunteer_thing_quantity", "[quantity] BETWEEN 1 AND 10000");
                    table.CheckConstraint("CK_volunteer_thing_type", "[type] IN ('vehicle','tools','materials','equipment','space','other')");
                    table.ForeignKey(
                        name: "FK_volunteer_thing_offer_id",
                        column: x => x.offer_id,
                        principalTable: "volunteer_offer",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_thing_photo",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    offer_id = table.Column<int>(type: "int", nullable: false),
                    photo_url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    sort_order = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_thing_photo", x => x.id);
                    table.ForeignKey(
                        name: "FK_volunteer_thing_photo_offer_id",
                        column: x => x.offer_id,
                        principalTable: "volunteer_thing",
                        principalColumn: "offer_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer",
                sql: "[status] IN ('checking','new','accepted','declined','withdrawn')");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_thing_photo_offer_id",
                table: "volunteer_thing_photo",
                column: "offer_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "volunteer_thing_photo");

            migrationBuilder.DropTable(
                name: "volunteer_thing");

            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer");

            // Without its facts a thing that waits for its check cannot be shown to anybody.
            migrationBuilder.Sql("UPDATE [volunteer_offer] SET [status] = 'withdrawn' WHERE [status] = 'checking'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer",
                sql: "[status] IN ('new','accepted','declined','withdrawn')");
        }
    }
}
