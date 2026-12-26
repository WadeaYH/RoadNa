using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class JobMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "job_message",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    author_id = table.Column<int>(type: "int", nullable: false),
                    body = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    photo_url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_message", x => x.id);
                    table.CheckConstraint("CK_job_message_body", "[body] <> '' OR [photo_url] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_job_message_author_id",
                        column: x => x.author_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_job_message_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "job_message_read",
                columns: table => new
                {
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    last_message_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_message_read", x => new { x.work_order_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_job_message_read_last_message_id",
                        column: x => x.last_message_id,
                        principalTable: "job_message",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_job_message_read_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_job_message_read_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_job_message_author_id",
                table: "job_message",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "IX_job_message_work_order_id",
                table: "job_message",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_job_message_read_last_message_id",
                table: "job_message_read",
                column: "last_message_id");

            migrationBuilder.CreateIndex(
                name: "IX_job_message_read_user_id",
                table: "job_message_read",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "job_message_read");

            migrationBuilder.DropTable(
                name: "job_message");
        }
    }
}
