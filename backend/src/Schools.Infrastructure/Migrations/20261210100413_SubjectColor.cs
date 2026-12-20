using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Schools.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SubjectColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ColorIndex",
                table: "Subjects",
                type: "integer",
                nullable: true);

            // The subjects a school already has get different colours, in the order of their names.
            migrationBuilder.Sql("""
                update "Subjects" s set "ColorIndex" = n.i
                from (select "Id", (row_number() over (partition by "SchoolId" order by "Name") - 1) % 10 as i from "Subjects") n
                where n."Id" = s."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ColorIndex",
                table: "Subjects");
        }
    }
}
