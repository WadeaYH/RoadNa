using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class VolunteerProfileAndReportHelp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "hours_given",
                table: "volunteer_offer",
                type: "decimal(5,1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "items_given",
                table: "volunteer_offer",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "received_at",
                table: "volunteer_offer",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "items_given",
                table: "volunteer_application",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "volunteer_profile",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    can_work = table.Column<bool>(type: "bit", nullable: false),
                    can_lend = table.Column<bool>(type: "bit", nullable: false),
                    skills = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    free_days = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    free_times = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_profile", x => x.user_id);
                    table.CheckConstraint("CK_volunteer_profile_kind", "[can_work] = 1 OR [can_lend] = 1");
                    table.ForeignKey(
                        name: "FK_volunteer_profile_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_profile_municipality",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_profile_municipality", x => new { x.user_id, x.municipality_id });
                    table.ForeignKey(
                        name: "FK_volunteer_profile_municipality_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_profile_municipality_user_id",
                        column: x => x.user_id,
                        principalTable: "volunteer_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_profile_municipality_municipality_id",
                table: "volunteer_profile_municipality",
                column: "municipality_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "volunteer_profile_municipality");

            migrationBuilder.DropTable(
                name: "volunteer_profile");

            migrationBuilder.DropColumn(
                name: "hours_given",
                table: "volunteer_offer");

            migrationBuilder.DropColumn(
                name: "items_given",
                table: "volunteer_offer");

            migrationBuilder.DropColumn(
                name: "received_at",
                table: "volunteer_offer");

            migrationBuilder.DropColumn(
                name: "items_given",
                table: "volunteer_application");
        }
    }
}
