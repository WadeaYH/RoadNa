using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class AiDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_document",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    original_file_name = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    stored_file_name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    content_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    extracted_text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: true),
                    status = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false, defaultValue: "active"),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    updated_by_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_document", x => x.id);
                    table.CheckConstraint("CK_ai_document_status", "[status] IN ('active','blocked')");
                    table.ForeignKey(
                        name: "FK_ai_document_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_document_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_document_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ai_document_role",
                columns: table => new
                {
                    document_id = table.Column<int>(type: "int", nullable: false),
                    role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_document_role", x => new { x.document_id, x.role });
                    table.CheckConstraint("CK_ai_document_role_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
                    table.ForeignKey(
                        name: "FK_ai_document_role_document_id",
                        column: x => x.document_id,
                        principalTable: "ai_document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_document_created_by_id",
                table: "ai_document",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_document_municipality_id",
                table: "ai_document",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_document_updated_by_id",
                table: "ai_document",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "UQ_ai_document_stored_file_name",
                table: "ai_document",
                column: "stored_file_name",
                unique: true,
                filter: "[stored_file_name] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_document_role");

            migrationBuilder.DropTable(
                name: "ai_document");
        }
    }
}
