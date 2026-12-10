using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class VolunteerTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "volunteer_ad",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    posted_by_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    details = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    place = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    starts_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ends_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    spots = table.Column<int>(type: "int", nullable: false),
                    report_id = table.Column<int>(type: "int", nullable: true),
                    closed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_ad", x => x.id);
                    table.CheckConstraint("CK_volunteer_ad_kind", "[kind] IN ('work','resources')");
                    table.ForeignKey(
                        name: "FK_volunteer_ad_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_ad_posted_by_id",
                        column: x => x.posted_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_ad_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_policy",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    version = table.Column<int>(type: "int", nullable: false),
                    body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    changes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    published_by_id = table.Column<int>(type: "int", nullable: false),
                    published_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_policy", x => x.id);
                    table.ForeignKey(
                        name: "FK_volunteer_policy_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_policy_published_by_id",
                        column: x => x.published_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_application",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ad_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    decided_by_id = table.Column<int>(type: "int", nullable: true),
                    decided_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    hours_given = table.Column<decimal>(type: "decimal(5,1)", nullable: true),
                    applied_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_application", x => x.id);
                    table.CheckConstraint("CK_volunteer_application_status", "[status] IN ('pending','accepted','declined','withdrawn')");
                    table.ForeignKey(
                        name: "FK_volunteer_application_ad_id",
                        column: x => x.ad_id,
                        principalTable: "volunteer_ad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_application_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_application_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_offer",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    what = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    availability = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ad_id = table.Column<int>(type: "int", nullable: true),
                    report_id = table.Column<int>(type: "int", nullable: true),
                    decline_reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    decided_by_id = table.Column<int>(type: "int", nullable: true),
                    decided_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_offer", x => x.id);
                    table.CheckConstraint("CK_volunteer_offer_kind", "[kind] IN ('work','resources')");
                    table.CheckConstraint("CK_volunteer_offer_status", "[status] IN ('new','accepted','declined','withdrawn')");
                    table.ForeignKey(
                        name: "FK_volunteer_offer_ad_id",
                        column: x => x.ad_id,
                        principalTable: "volunteer_ad",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_offer_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_offer_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_offer_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_offer_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "volunteer_signature",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    policy_id = table.Column<int>(type: "int", nullable: false),
                    signature_png = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    typed_name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    signed_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_volunteer_signature", x => x.id);
                    table.CheckConstraint("CK_signature_mark", "[signature_png] IS NOT NULL OR [typed_name] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_volunteer_signature_policy_id",
                        column: x => x.policy_id,
                        principalTable: "volunteer_policy",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_volunteer_signature_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_ad_municipality_id",
                table: "volunteer_ad",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_ad_open",
                table: "volunteer_ad",
                columns: new[] { "closed_at", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_ad_posted_by_id",
                table: "volunteer_ad",
                column: "posted_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_ad_report_id",
                table: "volunteer_ad",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "UQ_volunteer_ad_code",
                table: "volunteer_ad",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_application_decided_by_id",
                table: "volunteer_application",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_application_user_id",
                table: "volunteer_application",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "UX_volunteer_application_once",
                table: "volunteer_application",
                columns: new[] { "ad_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_offer_ad_id",
                table: "volunteer_offer",
                column: "ad_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_offer_decided_by_id",
                table: "volunteer_offer",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_offer_municipality_id",
                table: "volunteer_offer",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_offer_report_id",
                table: "volunteer_offer",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_offer_user_id",
                table: "volunteer_offer",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_policy_published_by_id",
                table: "volunteer_policy",
                column: "published_by_id");

            migrationBuilder.CreateIndex(
                name: "UX_volunteer_policy_version",
                table: "volunteer_policy",
                columns: new[] { "municipality_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_signature_policy_id",
                table: "volunteer_signature",
                column: "policy_id");

            migrationBuilder.CreateIndex(
                name: "IX_volunteer_signature_user_id",
                table: "volunteer_signature",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "volunteer_application");

            migrationBuilder.DropTable(
                name: "volunteer_offer");

            migrationBuilder.DropTable(
                name: "volunteer_signature");

            migrationBuilder.DropTable(
                name: "volunteer_ad");

            migrationBuilder.DropTable(
                name: "volunteer_policy");
        }
    }
}
