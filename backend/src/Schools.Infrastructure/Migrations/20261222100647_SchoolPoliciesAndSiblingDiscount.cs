using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Schools.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SchoolPoliciesAndSiblingDiscount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasSibling",
                table: "Students",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AmountDecimals",
                table: "Schools",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "CurrencySymbol",
                table: "Schools",
                type: "text",
                nullable: false,
                defaultValue: "₪");

            migrationBuilder.AddColumn<bool>(
                name: "FinancialRemindersEnabled",
                table: "Schools",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SiblingDiscountPercent",
                table: "Schools",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasSibling",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "AmountDecimals",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "CurrencySymbol",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "FinancialRemindersEnabled",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "SiblingDiscountPercent",
                table: "Schools");
        }
    }
}
