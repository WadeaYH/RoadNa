using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// The AI has one more answer about an ad, "check": the work needs a trained person, so the manager looks first. Nothing that is saved changes here;
    /// answers of older rules are deleted and asked again by the site itself (VolunteerFitRepository.ForgetOldAsync).
    /// </summary>
    public partial class VolunteerFitCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_fit_answer",
                table: "volunteer_fit");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_fit_answer",
                table: "volunteer_fit",
                sql: "[answer] IN ('helps','check','anyone','no')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old check does not know the word. The answer is only a note for the suggestions and is asked again.
            migrationBuilder.Sql("DELETE FROM [volunteer_fit] WHERE [answer] = 'check';");

            migrationBuilder.DropCheckConstraint(
                name: "CK_volunteer_fit_answer",
                table: "volunteer_fit");

            migrationBuilder.AddCheckConstraint(
                name: "CK_volunteer_fit_answer",
                table: "volunteer_fit",
                sql: "[answer] IN ('helps','anyone','no')");
        }
    }
}
