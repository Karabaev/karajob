using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Karajob.Migrations.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddJobBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "JobBoardId",
                table: "Vacancies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JobBoards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", nullable: false),
                    Url = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobBoards", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vacancies_JobBoardId",
                table: "Vacancies",
                column: "JobBoardId");

            migrationBuilder.CreateIndex(
                name: "IX_JobBoards_NormalizedName",
                table: "JobBoards",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobBoards_Url",
                table: "JobBoards",
                column: "Url",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Vacancies_JobBoards_JobBoardId",
                table: "Vacancies",
                column: "JobBoardId",
                principalTable: "JobBoards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vacancies_JobBoards_JobBoardId",
                table: "Vacancies");

            migrationBuilder.DropTable(
                name: "JobBoards");

            migrationBuilder.DropIndex(
                name: "IX_Vacancies_JobBoardId",
                table: "Vacancies");

            migrationBuilder.DropColumn(
                name: "JobBoardId",
                table: "Vacancies");
        }
    }
}
