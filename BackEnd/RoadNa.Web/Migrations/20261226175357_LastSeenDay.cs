using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class LastSeenDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "last_seen_on",
                table: "app_user",
                type: "date",
                nullable: true);

            // Starts with the day (Jordan time, UTC+3) of the last sign-in, so nobody shows a wrong day at the start. Residents stay empty.
            migrationBuilder.Sql("UPDATE [app_user] SET [last_seen_on] = CAST(DATEADD(hour, 3, [last_login_at]) AS date) WHERE [last_login_at] IS NOT NULL AND [role] <> N'resident';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_seen_on",
                table: "app_user");
        }
    }
}
