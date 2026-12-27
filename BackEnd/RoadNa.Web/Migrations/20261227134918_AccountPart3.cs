using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// Test notes 3. New: how the city was found (on the account, and on the vote as it was at that time), the mark on a name, the key of the personal photo, and the table of email codes.
    /// Every new column may be empty: old accounts and votes stay "not known". Going back drops the columns and the table, so what was saved in them is lost: make a backup first.
    /// </summary>
    public partial class AccountPart3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "city_found_by",
                table: "proposal_vote",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "city_found_by",
                table: "app_user",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_state",
                table: "app_user",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "name_state_at",
                table: "app_user",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_key",
                table: "app_user",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sign_up_code",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    code_hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    browser_hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    sent_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    tries = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    confirmed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    used_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sign_up_code", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_proposal_vote_city_found_by",
                table: "proposal_vote",
                sql: "[city_found_by] IS NULL OR [city_found_by] IN ('location','hand')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_app_user_city_found_by",
                table: "app_user",
                sql: "[city_found_by] IS NULL OR [city_found_by] IN ('location','hand')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_app_user_name_state",
                table: "app_user",
                sql: "[name_state] IS NULL OR [name_state] IN ('look','asked')");

            migrationBuilder.CreateIndex(
                name: "IX_sign_up_code_email",
                table: "sign_up_code",
                columns: new[] { "email", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "IX_sign_up_code_sent_at",
                table: "sign_up_code",
                column: "sent_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sign_up_code");

            migrationBuilder.DropCheckConstraint(
                name: "CK_proposal_vote_city_found_by",
                table: "proposal_vote");

            migrationBuilder.DropCheckConstraint(
                name: "CK_app_user_city_found_by",
                table: "app_user");

            migrationBuilder.DropCheckConstraint(
                name: "CK_app_user_name_state",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "city_found_by",
                table: "proposal_vote");

            migrationBuilder.DropColumn(
                name: "city_found_by",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "name_state",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "name_state_at",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "photo_key",
                table: "app_user");
        }
    }
}
