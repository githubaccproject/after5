using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace After5.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NativeGoogleAndReviewAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NativeGoogleChallenges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nonce = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CodeChallenge = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NativeGoogleChallenges", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReviewCredentials",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Username = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewCredentials", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_ReviewCredentials_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NativeGoogleChallenges_ExpiresAt",
                table: "NativeGoogleChallenges",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewCredentials_Username",
                table: "ReviewCredentials",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NativeGoogleChallenges");

            migrationBuilder.DropTable(
                name: "ReviewCredentials");
        }
    }
}
