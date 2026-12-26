using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class FreeTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "free_time",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    offer_id = table.Column<int>(type: "int", nullable: true),
                    kind = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                    weekdays = table.Column<byte>(type: "tinyint", nullable: false),
                    every_weeks = table.Column<byte>(type: "tinyint", nullable: false),
                    from_minute = table.Column<short>(type: "smallint", nullable: true),
                    to_minute = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_free_time", x => x.id);
                    table.CheckConstraint("CK_free_time_days", "([kind] = 'repeat' AND [weekdays] BETWEEN 1 AND 127 AND [every_weeks] IN (1,2)) OR ([kind] <> 'repeat' AND [weekdays] = 0 AND [every_weeks] = 1 AND [ends_on] IS NOT NULL)");
                    table.CheckConstraint("CK_free_time_hours", "([from_minute] IS NULL AND [to_minute] IS NULL) OR ([from_minute] >= 0 AND [to_minute] > [from_minute] AND [to_minute] <= 1440)");
                    table.CheckConstraint("CK_free_time_kind", "[kind] IN ('dates','period','repeat')");
                    table.CheckConstraint("CK_free_time_order", "[ends_on] IS NULL OR [ends_on] >= [starts_on]");
                    table.CheckConstraint("CK_free_time_owner", "([user_id] IS NULL AND [offer_id] IS NOT NULL) OR ([user_id] IS NOT NULL AND [offer_id] IS NULL)");
                    table.ForeignKey(
                        name: "FK_free_time_offer_id",
                        column: x => x.offer_id,
                        principalTable: "volunteer_offer",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_free_time_user_id",
                        column: x => x.user_id,
                        principalTable: "volunteer_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "free_time_date",
                columns: table => new
                {
                    free_time_id = table.Column<int>(type: "int", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_free_time_date", x => new { x.free_time_id, x.day });
                    table.ForeignKey(
                        name: "FK_free_time_date_free_time_id",
                        column: x => x.free_time_id,
                        principalTable: "free_time",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_free_time_offer_id",
                table: "free_time",
                column: "offer_id");

            migrationBuilder.CreateIndex(
                name: "IX_free_time_user_id",
                table: "free_time",
                column: "user_id");

            // "My days" from before the calendar: days and parts of the day become times that come back every week. Morning is 8 to 12,
            // afternoon 12 to 5 pm, evening 5 to 9 pm (the quick choices of js/time-pick.js); parts that follow each other become one time.
            migrationBuilder.Sql("""
                WITH old AS (
                    SELECT user_id, updated_at,
                        CASE WHEN free_days LIKE '%sun%' THEN 1 ELSE 0 END + CASE WHEN free_days LIKE '%mon%' THEN 2 ELSE 0 END + CASE WHEN free_days LIKE '%tue%' THEN 4 ELSE 0 END
                        + CASE WHEN free_days LIKE '%wed%' THEN 8 ELSE 0 END + CASE WHEN free_days LIKE '%thu%' THEN 16 ELSE 0 END + CASE WHEN free_days LIKE '%fri%' THEN 32 ELSE 0 END
                        + CASE WHEN free_days LIKE '%sat%' THEN 64 ELSE 0 END AS days,
                        CASE WHEN free_times LIKE '%morning%' THEN 1 ELSE 0 END + CASE WHEN free_times LIKE '%afternoon%' THEN 2 ELSE 0 END + CASE WHEN free_times LIKE '%evening%' THEN 4 ELSE 0 END AS parts
                    FROM volunteer_profile WHERE free_days <> '' OR free_times <> '')
                INSERT INTO free_time (user_id, kind, starts_on, weekdays, every_weeks, from_minute, to_minute, created_at)
                SELECT old.user_id, 'repeat', CAST(DATEADD(hour, 3, old.updated_at) AS date), CASE old.days WHEN 0 THEN 127 ELSE old.days END, 1, h.from_minute, h.to_minute, old.updated_at
                FROM old JOIN (VALUES (0, NULL, NULL), (1, 480, 720), (2, 720, 1020), (3, 480, 1020), (4, 1020, 1260), (5, 480, 720), (5, 1020, 1260), (6, 720, 1260), (7, NULL, NULL))
                    AS h (parts, from_minute, to_minute) ON h.parts = old.parts;
                """);

            migrationBuilder.DropColumn(
                name: "free_days",
                table: "volunteer_profile");

            migrationBuilder.DropColumn(
                name: "free_times",
                table: "volunteer_profile");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "free_days",
                table: "volunteer_profile",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "free_times",
                table: "volunteer_profile",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            // Only what the old columns can say comes back: the days of the week and the parts of the day. Picked dates and periods are lost.
            migrationBuilder.Sql("""
                UPDATE p SET
                    free_days = STUFF((SELECT ',' + d.name FROM (VALUES (1, 'sun'), (2, 'mon'), (4, 'tue'), (8, 'wed'), (16, 'thu'), (32, 'fri'), (64, 'sat')) AS d (bit, name)
                        WHERE EXISTS (SELECT 1 FROM free_time t WHERE t.user_id = p.user_id AND t.weekdays & d.bit <> 0) ORDER BY d.bit FOR XML PATH('')), 1, 1, ''),
                    free_times = STUFF((SELECT ',' + h.name FROM (VALUES (480, 720, 'morning'), (720, 1020, 'afternoon'), (1020, 1260, 'evening')) AS h (from_minute, to_minute, name)
                        WHERE EXISTS (SELECT 1 FROM free_time t WHERE t.user_id = p.user_id AND t.kind = 'repeat' AND (t.from_minute IS NULL OR (t.from_minute < h.to_minute AND t.to_minute > h.from_minute)))
                        ORDER BY h.from_minute FOR XML PATH('')), 1, 1, '')
                FROM volunteer_profile p
                WHERE EXISTS (SELECT 1 FROM free_time t WHERE t.user_id = p.user_id AND t.kind = 'repeat' AND (t.from_minute IS NULL OR (t.from_minute < 1260 AND t.to_minute > 480)));
                """);

            migrationBuilder.DropTable(
                name: "free_time_date");

            migrationBuilder.DropTable(
                name: "free_time");
        }
    }
}
