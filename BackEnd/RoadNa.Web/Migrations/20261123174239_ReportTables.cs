using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class ReportTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "report",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    reference = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    reporter_id = table.Column<int>(type: "int", nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    area_id = table.Column<int>(type: "int", nullable: true),
                    title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    lat = table.Column<decimal>(type: "decimal(9,6)", nullable: false),
                    lng = table.Column<decimal>(type: "decimal(9,6)", nullable: false),
                    priority = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    stage = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    source = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ai_priority = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    ai_summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    duplicate_of_id = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report", x => x.id);
                    table.CheckConstraint("CK_report_ai_priority", "[ai_priority] IN ('low','medium','high','critical')");
                    table.CheckConstraint("CK_report_priority", "[priority] IN ('low','medium','high','critical')");
                    table.CheckConstraint("CK_report_source", "[source] IN ('resident','staff','proposal')");
                    table.CheckConstraint("CK_report_stage", "[stage] IN ('review','waiting','assigned','in_progress','checking','closed','rejected','merged','withdrawn')");
                    table.ForeignKey(
                        name: "FK_report_area_id",
                        column: x => x.area_id,
                        principalTable: "area",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_category_id",
                        column: x => x.category_id,
                        principalTable: "category",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_duplicate_of_id",
                        column: x => x.duplicate_of_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_reporter_id",
                        column: x => x.reporter_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "comment",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    report_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comment", x => x.id);
                    table.ForeignKey(
                        name: "FK_comment_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_comment_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "rating",
                columns: table => new
                {
                    report_id = table.Column<int>(type: "int", nullable: false),
                    stars = table.Column<byte>(type: "tinyint", nullable: false),
                    comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rating", x => x.report_id);
                    table.CheckConstraint("CK_rating_stars", "[stars] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_rating_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_event",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    report_id = table.Column<int>(type: "int", nullable: false),
                    actor_id = table.Column<int>(type: "int", nullable: true),
                    event_type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_event", x => x.id);
                    table.CheckConstraint("CK_report_event_event_type", "[event_type] IN ('received','reviewed','assigned','in_progress','checking','closed','rejected','merged','withdrawn','reopened','edited')");
                    table.ForeignKey(
                        name: "FK_report_event_actor_id",
                        column: x => x.actor_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_event_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_follow",
                columns: table => new
                {
                    report_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_follow", x => new { x.report_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_report_follow_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_follow_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_photo",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    report_id = table.Column<int>(type: "int", nullable: false),
                    url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_photo", x => x.id);
                    table.ForeignKey(
                        name: "FK_report_photo_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_vote",
                columns: table => new
                {
                    report_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_vote", x => new { x.report_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_report_vote_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_report_vote_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_comment_report_id",
                table: "comment",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "IX_comment_user_id",
                table: "comment",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_area_id",
                table: "report",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_category_id",
                table: "report",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_duplicate_of_id",
                table: "report",
                column: "duplicate_of_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_location",
                table: "report",
                columns: new[] { "lat", "lng" });

            migrationBuilder.CreateIndex(
                name: "IX_report_reporter_id",
                table: "report",
                column: "reporter_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_stage",
                table: "report",
                columns: new[] { "municipality_id", "stage", "created_at" });

            migrationBuilder.CreateIndex(
                name: "UQ_report_reference",
                table: "report",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_report_event_actor_id",
                table: "report_event",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_event_report_id",
                table: "report_event",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_follow_user_id",
                table: "report_follow",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_photo_report_id",
                table: "report_photo",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "IX_report_vote_user_id",
                table: "report_vote",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comment");

            migrationBuilder.DropTable(
                name: "rating");

            migrationBuilder.DropTable(
                name: "report_event");

            migrationBuilder.DropTable(
                name: "report_follow");

            migrationBuilder.DropTable(
                name: "report_photo");

            migrationBuilder.DropTable(
                name: "report_vote");

            migrationBuilder.DropTable(
                name: "report");
        }
    }
}
