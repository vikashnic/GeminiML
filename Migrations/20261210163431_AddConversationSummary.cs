using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniAIAssistant.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddConversationSummary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConversationSummary",
                table: "Chats",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SummaryThroughMessageId",
                table: "Chats",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConversationSummary",
                table: "Chats");

            migrationBuilder.DropColumn(
                name: "SummaryThroughMessageId",
                table: "Chats");
        }
    }
}
