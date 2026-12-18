using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class SeparateStallNumberFromLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Location",
                table: "Stalls",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<string>(
                name: "StallNumber",
                table: "Stalls",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Location", "StallNumber" },
                values: new object[] { "Near Lagoon Entrance", "1" });

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Location", "StallNumber" },
                values: new object[] { "Near Main Bldg.", null });

            migrationBuilder.Sql(@"
                UPDATE Stalls
                SET StallNumber = UPPER(LEFT(LTRIM(RTRIM(SUBSTRING(Location, CHARINDEX('#', Location) + 1, LEN(Location)))), 10)),
                    Location = N'Near Lagoon Entrance'
                WHERE Id NOT IN (1, 2)
                  AND StallNumber IS NULL
                  AND Location LIKE N'Stall #%'
                  AND LEN(LTRIM(RTRIM(SUBSTRING(Location, CHARINDEX('#', Location) + 1, LEN(Location))))) > 0;
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Stalls_StallNumber",
                table: "Stalls",
                column: "StallNumber",
                unique: true,
                filter: "[StallNumber] IS NOT NULL AND [IsActive] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Stalls_StallNumber",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "StallNumber",
                table: "Stalls");

            migrationBuilder.AlterColumn<string>(
                name: "Location",
                table: "Stalls",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 1,
                column: "Location",
                value: "Stall #1");

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                column: "Location",
                value: "Stall #2");
        }
    }
}
