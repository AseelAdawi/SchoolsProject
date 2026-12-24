using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Schools.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StudentAttendanceNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Attendances",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Note",
                table: "Attendances");
        }
    }
}
