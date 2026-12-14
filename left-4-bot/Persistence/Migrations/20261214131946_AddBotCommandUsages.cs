using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace left_4_bot.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBotCommandUsages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BotCommandUsages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TelegramUserId = table.Column<long>(type: "INTEGER", nullable: false),
                    Command = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CalledAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BotCommandUsages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BotCommandUsages_CalledAt",
                table: "BotCommandUsages",
                column: "CalledAt");

            migrationBuilder.CreateIndex(
                name: "IX_BotCommandUsages_TelegramUserId_Command",
                table: "BotCommandUsages",
                columns: new[] { "TelegramUserId", "Command" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BotCommandUsages");
        }
    }
}
