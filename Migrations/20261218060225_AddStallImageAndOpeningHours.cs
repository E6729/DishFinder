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

            // Guard ImageUrl in case a teammate's DB already has it from the picture-property branch
            migrationBuilder.Sql(
                """
                IF COL_LENGTH(N'dbo.Stalls', N'ImageUrl') IS NULL
                    ALTER TABLE [Stalls] ADD [ImageUrl] nvarchar(500) NULL;
                ELSE
                    ALTER TABLE [Stalls] ALTER COLUMN [ImageUrl] nvarchar(500) NULL;
                """);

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
                columns: new[] { "ClosingTime", "OpeningTime", "OperatingDays" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "ClosingTime", "OpeningTime", "OperatingDays" },
                values: new object[] { null, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosingTime",
                table: "Stalls");

            migrationBuilder.Sql(
                """
                IF COL_LENGTH(N'dbo.Stalls', N'ImageUrl') IS NOT NULL
                    ALTER TABLE [Stalls] DROP COLUMN [ImageUrl];
                """);

            migrationBuilder.DropColumn(
                name: "OpeningTime",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "OperatingDays",
                table: "Stalls");
        }
    }
}
