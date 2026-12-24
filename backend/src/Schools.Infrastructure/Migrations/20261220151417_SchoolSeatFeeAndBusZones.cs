using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Schools.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SchoolSeatFeeAndBusZones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BusZoneId",
                table: "Students",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SeatReservationFee",
                table: "Schools",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BusZones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Fare = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusZones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusZones_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Students_BusZoneId",
                table: "Students",
                column: "BusZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_BusZones_SchoolId",
                table: "BusZones",
                column: "SchoolId");

            migrationBuilder.AddForeignKey(
                name: "FK_Students_BusZones_BusZoneId",
                table: "Students",
                column: "BusZoneId",
                principalTable: "BusZones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Students_BusZones_BusZoneId",
                table: "Students");

            migrationBuilder.DropTable(
                name: "BusZones");

            migrationBuilder.DropIndex(
                name: "IX_Students_BusZoneId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "BusZoneId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "SeatReservationFee",
                table: "Schools");
        }
    }
}
