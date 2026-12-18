using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class AddStallImageAndOpeningHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "ClosingTime",
                table: "Stalls",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "Stalls",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "OpeningTime",
                table: "Stalls",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperatingDays",
                table: "Stalls",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ClosingTime", "ImageUrl", "OpeningTime", "OperatingDays" },
                values: new object[] { null, null, null, null });

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "ClosingTime", "ImageUrl", "OpeningTime", "OperatingDays" },
                values: new object[] { null, null, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosingTime",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "OpeningTime",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "OperatingDays",
                table: "Stalls");
        }
    }
}
