using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class VolunteerFits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "volunteer_fit",
                columns: table => new
                {
                    ad_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    words = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false, collation: "Latin1_General_100_BIN2"),
                    answer = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    model = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    judged_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_fit", x => new { x.ad_id, x.kind, x.words });
                    table.CheckConstraint("CK_volunteer_fit_answer", "[answer] IN ('helps','anyone','no')");
                    table.CheckConstraint("CK_volunteer_fit_kind", "[kind] IN ('person','thing')");
                    table.ForeignKey(
                        name: "FK_volunteer_fit_ad_id",
                        column: x => x.ad_id,
                        principalTable: "volunteer_ad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "volunteer_fit");
        }
    }
}
