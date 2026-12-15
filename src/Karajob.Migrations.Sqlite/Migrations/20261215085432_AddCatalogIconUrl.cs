using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Karajob.Migrations.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogIconUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IconUrl",
                table: "Platforms",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IconUrl",
                table: "Engines",
                type: "TEXT",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000701"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000702"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000703"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000704"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000705"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Engines",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000706"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Platforms",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000501"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Platforms",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000502"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Platforms",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000503"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Platforms",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000504"),
                column: "IconUrl",
                value: null);

            migrationBuilder.UpdateData(
                table: "Platforms",
                keyColumn: "Id",
                keyValue: new Guid("019a7c1e-0000-7000-8000-000000000505"),
                column: "IconUrl",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IconUrl",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "IconUrl",
                table: "Engines");
        }
    }
}
