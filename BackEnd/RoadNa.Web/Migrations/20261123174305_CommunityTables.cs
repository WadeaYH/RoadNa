using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class CommunityTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proposal",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    area_id = table.Column<int>(type: "int", nullable: true),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    question = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    closes_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposal", x => x.id);
                    table.ForeignKey(
                        name: "FK_proposal_area_id",
                        column: x => x.area_id,
                        principalTable: "area",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proposal_decision",
                columns: table => new
                {
                    proposal_id = table.Column<int>(type: "int", nullable: false),
                    decided_by_id = table.Column<int>(type: "int", nullable: false),
                    choice = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    message = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    decided_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposal_decision", x => x.proposal_id);
                    table.CheckConstraint("CK_proposal_decision_choice", "[choice] IN ('go_ahead','not_now','change_plan')");
                    table.ForeignKey(
                        name: "FK_proposal_decision_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_decision_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "proposal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proposal_option",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    proposal_id = table.Column<int>(type: "int", nullable: false),
                    label = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    sort_order = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposal_option", x => x.id);
                    table.ForeignKey(
                        name: "FK_proposal_option_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "proposal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proposal_vote",
                columns: table => new
                {
                    proposal_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    option_id = table.Column<int>(type: "int", nullable: false),
                    voted_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    changed_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposal_vote", x => new { x.proposal_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_proposal_vote_option_id",
                        column: x => x.option_id,
                        principalTable: "proposal_option",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_vote_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "proposal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_vote_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proposal_area_id",
                table: "proposal",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "IX_proposal_created_by_id",
                table: "proposal",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_proposal_municipality_id",
                table: "proposal",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_proposal_decision_decided_by_id",
                table: "proposal_decision",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "UX_proposal_option_order",
                table: "proposal_option",
                columns: new[] { "proposal_id", "sort_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proposal_vote_option_id",
                table: "proposal_vote",
                column: "option_id");

            migrationBuilder.CreateIndex(
                name: "IX_proposal_vote_user_id",
                table: "proposal_vote",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposal_decision");

            migrationBuilder.DropTable(
                name: "proposal_vote");

            migrationBuilder.DropTable(
                name: "proposal_option");

            migrationBuilder.DropTable(
                name: "proposal");
        }
    }
}
