using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Karajob.Migrations.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddMeetingToApplicationEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CalendarEventId",
                table: "ApplicationEvents",
                type: "TEXT",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CalendarEventUrl",
                table: "ApplicationEvents",
                type: "TEXT",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeetingCallUrl",
                table: "ApplicationEvents",
                type: "TEXT",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MeetingEndUtc",
                table: "ApplicationEvents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeetingTimeZoneId",
                table: "ApplicationEvents",
                type: "TEXT",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CalendarEventId",
                table: "ApplicationEvents");

            migrationBuilder.DropColumn(
                name: "CalendarEventUrl",
                table: "ApplicationEvents");

            migrationBuilder.DropColumn(
                name: "MeetingCallUrl",
                table: "ApplicationEvents");

            migrationBuilder.DropColumn(
                name: "MeetingEndUtc",
                table: "ApplicationEvents");

            migrationBuilder.DropColumn(
                name: "MeetingTimeZoneId",
                table: "ApplicationEvents");
        }
    }
}
