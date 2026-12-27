using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// Test notes 4. New: the table of votes that ended early or were cancelled, one row per vote, and the view of vote states knows "cancelled".
    /// Nothing that is saved changes. Going back drops the table: a cancelled vote is then an open or closed vote again, and the reasons are lost. Make a backup first.
    /// </summary>
    public partial class VoteEnd : Migration
    {
        private const string View = """
            ALTER VIEW [vw_proposal_status] AS SELECT p.[id] AS proposal_id,
              CASE WHEN EXISTS (SELECT 1 FROM [proposal_decision] d WHERE d.[proposal_id] = p.[id]) THEN 'decided' WHEN EXISTS (SELECT 1 FROM [proposal_end] e WHERE e.[proposal_id] = p.[id] AND e.[kind] = 'cancelled') THEN 'cancelled' WHEN p.[closes_at] <= SYSUTCDATETIME() THEN 'closed' ELSE 'open' END AS status
              FROM [proposal] p;
            """;

        // As it was made in SqlViews.
        private const string ViewBefore = """
            ALTER VIEW [vw_proposal_status] AS SELECT p.[id] AS proposal_id,
              CASE WHEN EXISTS (SELECT 1 FROM [proposal_decision] d WHERE d.[proposal_id] = p.[id]) THEN 'decided' WHEN p.[closes_at] <= SYSUTCDATETIME() THEN 'closed' ELSE 'open' END AS status
              FROM [proposal] p;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proposal_end",
                columns: table => new
                {
                    proposal_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    reason = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    ended_by_id = table.Column<int>(type: "int", nullable: false),
                    ended_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    first_closes_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposal_end", x => x.proposal_id);
                    table.CheckConstraint("CK_proposal_end_kind", "[kind] IN ('early','cancelled')");
                    table.ForeignKey(
                        name: "FK_proposal_end_ended_by_id",
                        column: x => x.ended_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposal_end_proposal_id",
                        column: x => x.proposal_id,
                        principalTable: "proposal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proposal_end_ended_by_id",
                table: "proposal_end",
                column: "ended_by_id");

            migrationBuilder.Sql(View);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ViewBefore);   // first, because the new view reads the table

            migrationBuilder.DropTable(
                name: "proposal_end");
        }
    }
}
