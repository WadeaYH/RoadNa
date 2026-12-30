using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// The city can invite a person to an ad: volunteer_application.status also knows "invited" and "ended", and invited_times counts the invitations.
    /// Nothing that is saved changes. Going back closes the invitations without an answer, because the old check does not know the words.
    /// </summary>
    public partial class VolunteerInvite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_application_status",
                table: "volunteer_application");

            migrationBuilder.AddColumn<byte>(
                name: "invited_times",
                table: "volunteer_application",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_application_status",
                table: "volunteer_application",
                sql: "[status] IN ('pending','invited','accepted','declined','withdrawn','ended')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [volunteer_application] SET [status] = 'withdrawn' WHERE [status] IN ('invited','ended');");

            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_application_status",
                table: "volunteer_application");

            migrationBuilder.DropColumn(
                name: "invited_times",
                table: "volunteer_application");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_application_status",
                table: "volunteer_application",
                sql: "[status] IN ('pending','accepted','declined','withdrawn')");
        }
    }
}
