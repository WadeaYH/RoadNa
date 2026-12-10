using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class MoneyTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "budget",
                columns: table => new
                {
                    department_id = table.Column<int>(type: "int", nullable: false),
                    year = table.Column<short>(type: "smallint", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(12,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_budget", x => new { x.department_id, x.year });
                    table.ForeignKey(
                        name: "FK_budget_department_id",
                        column: x => x.department_id,
                        principalTable: "department",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "budget_transfer",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    from_department_id = table.Column<int>(type: "int", nullable: false),
                    to_department_id = table.Column<int>(type: "int", nullable: false),
                    year = table.Column<short>(type: "smallint", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(12,2)", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    moved_by_id = table.Column<int>(type: "int", nullable: false),
                    moved_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_budget_transfer", x => x.id);
                    table.CheckConstraint("CK_budget_transfer", "[from_department_id] <> [to_department_id] AND [amount] > 0");
                    table.ForeignKey(
                        name: "FK_budget_transfer_from_department_id",
                        column: x => x.from_department_id,
                        principalTable: "department",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_budget_transfer_moved_by_id",
                        column: x => x.moved_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_budget_transfer_to_department_id",
                        column: x => x.to_department_id,
                        principalTable: "department",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sla_target",
                columns: table => new
                {
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    priority = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    respond_hours = table.Column<short>(type: "smallint", nullable: false),
                    fix_hours = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_target", x => new { x.municipality_id, x.priority });
                    table.CheckConstraint("CK_sla_target_priority", "[priority] IN ('low','medium','high','critical')");
                    table.ForeignKey(
                        name: "FK_sla_target_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_cost",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(12,2)", nullable: false),
                    note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    recorded_by_id = table.Column<int>(type: "int", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_cost", x => x.id);
                    table.CheckConstraint("CK_work_cost_amount", "[amount] >= 0");
                    table.CheckConstraint("CK_work_cost_kind", "[kind] IN ('labour','materials','equipment')");
                    table.ForeignKey(
                        name: "FK_work_cost_recorded_by_id",
                        column: x => x.recorded_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_cost_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_budget_transfer_from_department_id",
                table: "budget_transfer",
                column: "from_department_id");

            migrationBuilder.CreateIndex(
                name: "IX_budget_transfer_moved_by_id",
                table: "budget_transfer",
                column: "moved_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_budget_transfer_to_department_id",
                table: "budget_transfer",
                column: "to_department_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_cost_recorded_by_id",
                table: "work_cost",
                column: "recorded_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_cost_work_order_id",
                table: "work_cost",
                column: "work_order_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "budget");

            migrationBuilder.DropTable(
                name: "budget_transfer");

            migrationBuilder.DropTable(
                name: "sla_target");

            migrationBuilder.DropTable(
                name: "work_cost");
        }
    }
}
