using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniAIAssistant.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddGeminiTokenUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CandidatesTokenCount",
                table: "ChatMessages",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PromptTokenCount",
                table: "ChatMessages",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ThoughtsTokenCount",
                table: "ChatMessages",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalTokenCount",
                table: "ChatMessages",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CandidatesTokenCount",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "PromptTokenCount",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "ThoughtsTokenCount",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "TotalTokenCount",
                table: "ChatMessages");
        }
    }
}
