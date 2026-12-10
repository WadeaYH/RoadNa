using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class FieldWorkTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_order",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    report_id = table.Column<int>(type: "int", nullable: false),
                    team_id = table.Column<int>(type: "int", nullable: false),
                    assigned_by_id = table.Column<int>(type: "int", nullable: false),
                    rework_of_id = table.Column<int>(type: "int", nullable: true),
                    status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    queue_position = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    due_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order", x => x.id);
                    table.CheckConstraint("CK_work_order_status", "[status] IN ('assigned','on_way','arrived','in_progress','checking','sent_back','returned','approved')");
                    table.ForeignKey(
                        name: "FK_work_order_assigned_by_id",
                        column: x => x.assigned_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_order_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_order_rework_of_id",
                        column: x => x.rework_of_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_order_team_id",
                        column: x => x.team_id,
                        principalTable: "team",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "deadline_extension",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    extended_by_id = table.Column<int>(type: "int", nullable: false),
                    new_due_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    residents_told = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deadline_extension", x => x.id);
                    table.CheckConstraint("CK_deadline_extension_reason", "[reason] IN ('materials','weather','emergency','access','other')");
                    table.ForeignKey(
                        name: "FK_deadline_extension_extended_by_id",
                        column: x => x.extended_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_deadline_extension_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "escalation",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    raised_by_id = table.Column<int>(type: "int", nullable: false),
                    sent_to_id = table.Column<int>(type: "int", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    raised_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_escalation", x => x.id);
                    table.ForeignKey(
                        name: "FK_escalation_raised_by_id",
                        column: x => x.raised_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_escalation_sent_to_id",
                        column: x => x.sent_to_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_escalation_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reopen_request",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    report_id = table.Column<int>(type: "int", nullable: false),
                    requested_by_id = table.Column<int>(type: "int", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    work_order_id = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reopen_request", x => x.id);
                    table.ForeignKey(
                        name: "FK_reopen_request_report_id",
                        column: x => x.report_id,
                        principalTable: "report",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reopen_request_requested_by_id",
                        column: x => x.requested_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reopen_request_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_check",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    supervisor_id = table.Column<int>(type: "int", nullable: false),
                    decision = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ai_reassessment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    checked_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_check", x => x.id);
                    table.CheckConstraint("CK_work_check_decision", "[decision] IN ('approved','sent_back')");
                    table.ForeignKey(
                        name: "FK_work_check_supervisor_id",
                        column: x => x.supervisor_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_check_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_note",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    author_id = table.Column<int>(type: "int", nullable: false),
                    body = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_note", x => x.id);
                    table.ForeignKey(
                        name: "FK_work_note_author_id",
                        column: x => x.author_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_note_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_order_event",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    actor_id = table.Column<int>(type: "int", nullable: true),
                    step = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_event", x => x.id);
                    table.CheckConstraint("CK_work_order_event_step", "[step] IN ('assigned','reassigned','on_way','arrived','in_progress','submitted','returned')");
                    table.ForeignKey(
                        name: "FK_work_order_event_actor_id",
                        column: x => x.actor_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_order_event_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_photo",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    taken_by_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    taken_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_photo", x => x.id);
                    table.CheckConstraint("CK_work_photo_kind", "[kind] IN ('before','after')");
                    table.ForeignKey(
                        name: "FK_work_photo_taken_by_id",
                        column: x => x.taken_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_photo_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "escalation_decision",
                columns: table => new
                {
                    escalation_id = table.Column<int>(type: "int", nullable: false),
                    decided_by_id = table.Column<int>(type: "int", nullable: false),
                    choice = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    message = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    decided_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_escalation_decision", x => x.escalation_id);
                    table.CheckConstraint("CK_escalation_decision_choice", "[choice] IN ('move_crew','call_help','overtime','extend','send_crew')");
                    table.ForeignKey(
                        name: "FK_escalation_decision_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_escalation_decision_escalation_id",
                        column: x => x.escalation_id,
                        principalTable: "escalation",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_deadline_extension_extended_by_id",
                table: "deadline_extension",
                column: "extended_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_deadline_extension_work_order_id",
                table: "deadline_extension",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_escalation_raised_by_id",
                table: "escalation",
                column: "raised_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_escalation_sent_to_id",
                table: "escalation",
                column: "sent_to_id");

            migrationBuilder.CreateIndex(
                name: "IX_escalation_work_order_id",
                table: "escalation",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_escalation_decision_decided_by_id",
                table: "escalation_decision",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_reopen_request_report_id",
                table: "reopen_request",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "IX_reopen_request_requested_by_id",
                table: "reopen_request",
                column: "requested_by_id");

            migrationBuilder.CreateIndex(
                name: "UQ_reopen_request_work_order_id",
                table: "reopen_request",
                column: "work_order_id",
                unique: true,
                filter: "[work_order_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_work_check_supervisor_id",
                table: "work_check",
                column: "supervisor_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_check_work_order_id",
                table: "work_check",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_note_author_id",
                table: "work_note",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_note_work_order_id",
                table: "work_note",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_assigned_by_id",
                table: "work_order",
                column: "assigned_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_queue",
                table: "work_order",
                columns: new[] { "team_id", "status", "queue_position" });

            migrationBuilder.CreateIndex(
                name: "IX_work_order_rework_of_id",
                table: "work_order",
                column: "rework_of_id");

            migrationBuilder.CreateIndex(
                name: "UQ_work_order_code",
                table: "work_order",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_work_order_one_open",
                table: "work_order",
                column: "report_id",
                unique: true,
                filter: "[status] IN ('assigned','on_way','arrived','in_progress','checking','sent_back')");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_event_actor_id",
                table: "work_order_event",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_event_work_order_id",
                table: "work_order_event",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_photo_taken_by_id",
                table: "work_photo",
                column: "taken_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_photo_work_order_id",
                table: "work_photo",
                column: "work_order_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deadline_extension");

            migrationBuilder.DropTable(
                name: "escalation_decision");

            migrationBuilder.DropTable(
                name: "reopen_request");

            migrationBuilder.DropTable(
                name: "work_check");

            migrationBuilder.DropTable(
                name: "work_note");

            migrationBuilder.DropTable(
                name: "work_order_event");

            migrationBuilder.DropTable(
                name: "work_photo");

            migrationBuilder.DropTable(
                name: "escalation");

            migrationBuilder.DropTable(
                name: "work_order");
        }
    }
}
