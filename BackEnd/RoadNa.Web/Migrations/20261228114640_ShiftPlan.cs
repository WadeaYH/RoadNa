using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// Letter d, Shifts: team_shift becomes the week plan of the crews, one row for a crew and a day. New: the day, the choice (day, evening,
    /// on call, off), who changed it last and when. The times may be empty, because on call and off have none.
    /// A row from before with exactly the times of the day shift (7 am to 3 pm in Jordan, 04:00 to 12:00 UTC) is kept as a Day plan. Who made it
    /// and when is not known, so both stay empty. Any other old row, or two for a crew and a day, stops the migration and nothing is changed.
    /// Going back empties the table: the plan is lost. Make a backup first.
    /// </summary>
    public partial class ShiftPlan : Migration
    {
        // Says what it found, so nobody has to open the database to see what these rows are.
        private const string OnlyDayShifts = """
            IF EXISTS (SELECT 1 FROM [team_shift] WHERE CAST([starts_at] AS time) <> '04:00' OR [ends_at] <> DATEADD(hour, 8, [starts_at]))
               OR EXISTS (SELECT 1 FROM [team_shift] GROUP BY [team_id], CAST([starts_at] AS date) HAVING COUNT(*) > 1)
            BEGIN
              DECLARE @found nvarchar(2000) = (SELECT CONCAT(COUNT(*), ' rows, ', COUNT(DISTINCT s.[team_id]), ' crews, from ', CONVERT(nvarchar(16), MIN(s.[starts_at]), 120), ' to ', CONVERT(nvarchar(16), MAX(s.[ends_at]), 120), ' UTC') FROM [team_shift] s);
              DECLARE @some nvarchar(1000) = (SELECT STRING_AGG(CONCAT(f.[name], ' ', CONVERT(nvarchar(16), f.[starts_at], 120), ' to ', CONVERT(nvarchar(16), f.[ends_at], 120)), '; ') FROM (SELECT TOP 8 t.[name], s.[starts_at], s.[ends_at] FROM [team_shift] s JOIN [team] t ON t.[id] = s.[team_id] ORDER BY s.[id]) f);
              DECLARE @stop nvarchar(2048) = LEFT(CONCAT('team_shift has rows from before the week plan: ', @found, '. The first ones: ', @some, '. Look at them first: nothing was changed.'), 2047);
              THROW 51001, @stop, 1;
            END;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(OnlyDayShifts);

            migrationBuilder.DropIndex(
                name: "IX_team_shift_team_id",
                table: "team_shift");

            migrationBuilder.AlterColumn<DateTime>(
                name: "starts_at",
                table: "team_shift",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<DateTime>(
                name: "ends_at",
                table: "team_shift",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AddColumn<DateTime>(
                name: "changed_at",
                table: "team_shift",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "changed_by_id",
                table: "team_shift",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "day",
                table: "team_shift",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "team_shift",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);

            // 04:00 UTC is 7 am of the same day in Jordan
            migrationBuilder.Sql("UPDATE [team_shift] SET [day] = CAST([starts_at] AS date), [kind] = 'day';");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "day",
                table: "team_shift",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "kind",
                table: "team_shift",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(8)",
                oldMaxLength: 8,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_team_shift_changed_by_id",
                table: "team_shift",
                column: "changed_by_id");

            migrationBuilder.CreateIndex(
                name: "UX_team_shift_day",
                table: "team_shift",
                columns: new[] { "team_id", "day" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_team_shift_kind",
                table: "team_shift",
                sql: "[kind] IN ('day','evening','on_call','off')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_team_shift_times",
                table: "team_shift",
                sql: "([kind] IN ('day','evening') AND [starts_at] IS NOT NULL AND [ends_at] IS NOT NULL) OR ([kind] IN ('on_call','off') AND [starts_at] IS NULL AND [ends_at] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_team_shift_changed_by_id",
                table: "team_shift",
                column: "changed_by_id",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM [team_shift];");   // on call and off have no times, and the old table asks for them

            migrationBuilder.DropForeignKey(
                name: "FK_team_shift_changed_by_id",
                table: "team_shift");

            migrationBuilder.DropIndex(
                name: "IX_team_shift_changed_by_id",
                table: "team_shift");

            migrationBuilder.DropIndex(
                name: "UX_team_shift_day",
                table: "team_shift");

            migrationBuilder.DropCheckConstraint(
                name: "CK_team_shift_kind",
                table: "team_shift");

            migrationBuilder.DropCheckConstraint(
                name: "CK_team_shift_times",
                table: "team_shift");

            migrationBuilder.DropColumn(
                name: "changed_at",
                table: "team_shift");

            migrationBuilder.DropColumn(
                name: "changed_by_id",
                table: "team_shift");

            migrationBuilder.DropColumn(
                name: "day",
                table: "team_shift");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "team_shift");

            migrationBuilder.AlterColumn<DateTime>(
                name: "starts_at",
                table: "team_shift",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "ends_at",
                table: "team_shift",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_team_shift_team_id",
                table: "team_shift",
                column: "team_id");
        }
    }
}
