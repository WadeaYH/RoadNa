using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// The city can ask one volunteer for one report: volunteer_offer.status also knows "asked". Nothing that is saved changes.
    /// Going back takes the open questions back, because the old check does not know the word.
    /// </summary>
    public partial class VolunteerAsk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer",
                sql: "[status] IN ('checking','new','asked','accepted','declined','withdrawn')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [volunteer_offer] SET [status] = 'withdrawn' WHERE [status] = 'asked';");

            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_offer_status",
                table: "volunteer_offer",
                sql: "[status] IN ('checking','new','accepted','declined','withdrawn')");
        }
    }
}
