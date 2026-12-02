using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Karajob.Migrations.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddAtsBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalPostingId",
                table: "Vacancies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExternalProvider",
                table: "Vacancies",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AtsBoardSlug",
                table: "Companies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AtsProvider",
                table: "Companies",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CareersUrl",
                table: "Companies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vacancies_UserId_ExternalProvider_ExternalPostingId",
                table: "Vacancies",
                columns: new[] { "UserId", "ExternalProvider", "ExternalPostingId" },
                unique: true,
                filter: "\"ExternalProvider\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Companies_AtsProvider_AtsBoardSlug",
                table: "Companies",
                columns: new[] { "AtsProvider", "AtsBoardSlug" },
                unique: true,
                filter: "\"AtsProvider\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vacancies_UserId_ExternalProvider_ExternalPostingId",
                table: "Vacancies");

            migrationBuilder.DropIndex(
                name: "IX_Companies_AtsProvider_AtsBoardSlug",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "ExternalPostingId",
                table: "Vacancies");

            migrationBuilder.DropColumn(
                name: "ExternalProvider",
                table: "Vacancies");

            migrationBuilder.DropColumn(
                name: "AtsBoardSlug",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "AtsProvider",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "CareersUrl",
                table: "Companies");
        }
    }
}
