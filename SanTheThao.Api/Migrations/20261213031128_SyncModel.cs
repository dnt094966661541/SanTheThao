using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanTheThao.Api_.Migrations
{
    /// <inheritdoc />
    public partial class SyncModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvatarUrl",
                table: "PlayGroups",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationSec",
                table: "MatchMessages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsPinned",
                table: "MatchMessages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "MatchMessages",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "text");

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "MatchMessages",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "MatchMessages",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MediaUrl",
                table: "MatchMessages",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PinnedAt",
                table: "MatchMessages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecalledAt",
                table: "MatchMessages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "MatchMessages",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "GroupMembers",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Member");

            migrationBuilder.CreateTable(
                name: "MessageHides",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageHides", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MessageStars",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageStars", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MatchMessages_MatchId_IsPinned",
                table: "MatchMessages",
                columns: new[] { "MatchId", "IsPinned" });

            migrationBuilder.CreateIndex(
                name: "IX_MessageHides_UserId_GroupId",
                table: "MessageHides",
                columns: new[] { "UserId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_MessageHides_UserId_MessageId",
                table: "MessageHides",
                columns: new[] { "UserId", "MessageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessageStars_UserId_GroupId",
                table: "MessageStars",
                columns: new[] { "UserId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_MessageStars_UserId_MessageId",
                table: "MessageStars",
                columns: new[] { "UserId", "MessageId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessageHides");

            migrationBuilder.DropTable(
                name: "MessageStars");

            migrationBuilder.DropIndex(
                name: "IX_MatchMessages_MatchId_IsPinned",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "AvatarUrl",
                table: "PlayGroups");

            migrationBuilder.DropColumn(
                name: "DurationSec",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "IsPinned",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "MediaUrl",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "PinnedAt",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "RecalledAt",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "MatchMessages");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "GroupMembers");
        }
    }
}
