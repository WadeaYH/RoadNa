using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class AiChatCard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "card",
                table: "ai_chat_source",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "card",
                table: "ai_chat_source");
        }
    }
}
