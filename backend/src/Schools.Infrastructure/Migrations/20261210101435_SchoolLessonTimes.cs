using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Schools.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SchoolLessonTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "DayStartsAt",
                table: "Schools",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(8, 0, 0));    // schools already there start at 08:00

            migrationBuilder.AddColumn<int>(
                name: "PeriodMinutes",
                table: "Schools",
                type: "integer",
                nullable: false,
                defaultValue: 45);    // and have 45-minute lessons
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DayStartsAt",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "PeriodMinutes",
                table: "Schools");
        }
    }
}
