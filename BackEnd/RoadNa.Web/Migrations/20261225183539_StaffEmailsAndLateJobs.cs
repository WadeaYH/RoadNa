using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class StaffEmailsAndLateJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "late_told_at",
                table: "work_order",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "email_decision_since",
                table: "user_setting",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "email_job_late_since",
                table: "user_setting",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "email_sent_back_since",
                table: "user_setting",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "emailed_at",
                table: "notification",
                type: "datetime2",
                nullable: true);

            // Jobs that are already late today count as told, so the first start does not send a message about each old one.
            migrationBuilder.Sql("""
                UPDATE w SET [late_told_at] = SYSUTCDATETIME()
                FROM [work_order] w JOIN [vw_work_order_due] d ON d.[work_order_id] = w.[id]
                WHERE w.[status] IN ('assigned', 'on_way', 'arrived', 'in_progress', 'checking', 'sent_back') AND d.[due_at] < SYSUTCDATETIME();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "late_told_at",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "email_decision_since",
                table: "user_setting");

            migrationBuilder.DropColumn(
                name: "email_job_late_since",
                table: "user_setting");

            migrationBuilder.DropColumn(
                name: "email_sent_back_since",
                table: "user_setting");

            migrationBuilder.DropColumn(
                name: "emailed_at",
                table: "notification");
        }
    }
}
