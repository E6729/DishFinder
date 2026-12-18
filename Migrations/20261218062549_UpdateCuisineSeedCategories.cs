using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCuisineSeedCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Campus Classic");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 4,
                column: "Name",
                value: "Noodles");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 6,
                column: "Name",
                value: "Snacks");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 8,
                column: "Name",
                value: "Dumplings & Siomai");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 10,
                column: "Name",
                value: "Waffles & Pancakes");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 12,
                column: "Name",
                value: "Beverages");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 13,
                column: "Name",
                value: "Variety");

            migrationBuilder.InsertData(
                table: "Cuisines",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 14, "Chicken" },
                    { 15, "Pasta" },
                    { 16, "Seafood" },
                    { 17, "Milk Tea" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 17);

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 1,
                column: "Name",
                value: "Ulam");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 4,
                column: "Name",
                value: "Noodles & Pasta");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 6,
                column: "Name",
                value: "Fried Snacks");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 8,
                column: "Name",
                value: "Appetizers");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 10,
                column: "Name",
                value: "Bakery");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 12,
                column: "Name",
                value: "Drinks");

            migrationBuilder.UpdateData(
                table: "Cuisines",
                keyColumn: "Id",
                keyValue: 13,
                column: "Name",
                value: "Salads");
        }
    }
}
