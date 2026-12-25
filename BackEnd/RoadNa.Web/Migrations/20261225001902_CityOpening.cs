using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class CityOpening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "border_source",
                table: "municipality",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "opened_at",
                table: "municipality",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "opened_by",
                table: "municipality",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_municipality_opened_by",
                table: "municipality",
                column: "opened_by");

            migrationBuilder.AddForeignKey(
                name: "FK_municipality_opened_by",
                table: "municipality",
                column: "opened_by",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Five cities were marked live before a city could be prepared, although nobody uses them. They go back to "getting ready",
            // so the super admin opens them when they are. One with a report, a resident or staff is left as it is. It is done here and
            // not at every start, or it would close a city again that was opened since.
            migrationBuilder.Sql("""
                UPDATE m SET status = 'setup'
                FROM municipality m
                WHERE m.code IN ('AM', 'ZA', 'AQ', 'SA', 'MA') AND m.status = 'live'
                  AND NOT EXISTS (SELECT 1 FROM report r WHERE r.municipality_id = m.id)
                  AND NOT EXISTS (SELECT 1 FROM app_user u WHERE u.municipality_id = m.id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_municipality_opened_by",
                table: "municipality");

            migrationBuilder.DropIndex(
                name: "IX_municipality_opened_by",
                table: "municipality");

            migrationBuilder.DropColumn(
                name: "border_source",
                table: "municipality");

            migrationBuilder.DropColumn(
                name: "opened_at",
                table: "municipality");

            migrationBuilder.DropColumn(
                name: "opened_by",
                table: "municipality");
        }
    }
}
