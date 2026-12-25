using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class AiChatsAndForYou : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "for_you",
                table: "user_setting",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "ai_chat",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    last_message_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_chat", x => x.id);
                    table.ForeignKey(
                        name: "FK_ai_chat_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ai_chat_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "for_you_card",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    card = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    choice = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: true),
                    place = table.Column<byte>(type: "tinyint", nullable: true),
                    reason = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    sentence = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    chosen_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_for_you_card", x => new { x.user_id, x.municipality_id, x.card });
                    table.CheckConstraint("CK_for_you_card_choice", "[choice] IN ('always','never')");
                    table.ForeignKey(
                        name: "FK_for_you_card_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_for_you_card_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_activity",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    municipality_id = table.Column<int>(type: "int", nullable: false),
                    role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    times = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_activity", x => new { x.user_id, x.municipality_id, x.role, x.week_start, x.kind, x.name });
                    table.CheckConstraint("CK_user_activity_kind", "[kind] IN ('page','subject')");
                    table.CheckConstraint("CK_user_activity_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
                    table.ForeignKey(
                        name: "FK_user_activity_municipality_id",
                        column: x => x.municipality_id,
                        principalTable: "municipality",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_activity_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ai_chat_message",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    chat_id = table.Column<int>(type: "int", nullable: false),
                    question = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    answer = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    state = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    asked_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    answered_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_chat_message", x => x.id);
                    table.CheckConstraint("CK_ai_chat_message_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
                    table.CheckConstraint("CK_ai_chat_message_state", "[state] IN ('writing','done','stopped','failed')");
                    table.ForeignKey(
                        name: "FK_ai_chat_message_chat_id",
                        column: x => x.chat_id,
                        principalTable: "ai_chat",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_chat_source",
                columns: table => new
                {
                    message_id = table.Column<int>(type: "int", nullable: false),
                    number = table.Column<byte>(type: "tinyint", nullable: false),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    section = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    passage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    document_id = table.Column<int>(type: "int", nullable: true),
                    file_name = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_chat_source", x => new { x.message_id, x.number });
                    table.ForeignKey(
                        name: "FK_ai_chat_source_document_id",
                        column: x => x.document_id,
                        principalTable: "ai_document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ai_chat_source_message_id",
                        column: x => x.message_id,
                        principalTable: "ai_chat_message",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_chat_municipality_id",
                table: "ai_chat",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_chat_user_id_municipality_id_last_message_at",
                table: "ai_chat",
                columns: new[] { "user_id", "municipality_id", "last_message_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_chat_message_chat_id",
                table: "ai_chat_message",
                column: "chat_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_chat_source_document_id",
                table: "ai_chat_source",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "IX_for_you_card_municipality_id",
                table: "for_you_card",
                column: "municipality_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_activity_municipality_id",
                table: "user_activity",
                column: "municipality_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_chat_source");

            migrationBuilder.DropTable(
                name: "for_you_card");

            migrationBuilder.DropTable(
                name: "user_activity");

            migrationBuilder.DropTable(
                name: "ai_chat_message");

            migrationBuilder.DropTable(
                name: "ai_chat");

            migrationBuilder.DropColumn(
                name: "for_you",
                table: "user_setting");
        }
    }
}
