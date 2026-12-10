using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class ProfileSettingsAndReportFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "home_area_id",
                table: "app_user",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "report_flag",
                columns: table => new
                {
                    report_id = table.Column<int>(type: "int", nullable: false),
                    flag = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_flag", x => new { x.report_id, x.flag });
                    table.CheckConstraint("CK_report_flag_flag", "[flag] IN ('traffic','pedestrians','school','night')");
                    table.ForeignKey(
                        name: "FK_report_flag_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_setting",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    show_first_name = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    allow_contact = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    notify_email = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    notify_push = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    notify_sms_critical = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    notify_weekly_digest = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_setting", x => x.user_id);
                    table.ForeignKey(
                        name: "FK_user_setting_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_app_user_home_area_id",
                table: "app_user",
                column: "home_area_id");

            migrationBuilder.AddForeignKey(
                name: "FK_app_user_home_area_id",
                table: "app_user",
                column: "home_area_id",
                principalTable: "area",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_app_user_home_area_id",
                table: "app_user");

            migrationBuilder.DropTable(
                name: "report_flag");

            migrationBuilder.DropTable(
                name: "user_setting");

            migrationBuilder.DropIndex(
                name: "IX_app_user_home_area_id",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "home_area_id",
                table: "app_user");
        }
    }
}
