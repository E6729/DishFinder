using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class UseCuisineTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Cuisine",
                table: "Stalls");

            migrationBuilder.AddColumn<int>(
                name: "CuisineId",
                table: "Stalls",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Cuisines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cuisines", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Cuisines",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Ulam (Filipino viands)" },
                    { 2, "Rice Meals" },
                    { 3, "Silog" },
                    { 4, "Noodles & Pasta" },
                    { 5, "Burgers & Sandwiches" },
                    { 6, "Fried Snacks" },
                    { 7, "Street Food" },
                    { 8, "Appetizers" },
                    { 9, "Desserts" },
                    { 10, "Bakery" },
                    { 11, "Coffee" },
                    { 12, "Milk Tea" },
                    { 13, "Drinks" },
                    { 14, "Health/Salads" }
                });

            migrationBuilder.UpdateData(
                table: "Reviews",
                keyColumn: "Id",
                keyValue: 1,
                column: "Comment",
                value: "yummy");

            migrationBuilder.UpdateData(
                table: "Reviews",
                keyColumn: "Id",
                keyValue: 2,
                column: "Comment",
                value: "solid alumsal");

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 1,
                column: "CuisineId",
                value: 3);

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                column: "CuisineId",
                value: 5);

            migrationBuilder.CreateIndex(
                name: "IX_Stalls_CuisineId",
                table: "Stalls",
                column: "CuisineId");

            migrationBuilder.AddForeignKey(
                name: "FK_Stalls_Cuisines_CuisineId",
                table: "Stalls",
                column: "CuisineId",
                principalTable: "Cuisines",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Stalls_Cuisines_CuisineId",
                table: "Stalls");

            migrationBuilder.DropTable(
                name: "Cuisines");

            migrationBuilder.DropIndex(
                name: "IX_Stalls_CuisineId",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "CuisineId",
                table: "Stalls");

            migrationBuilder.AddColumn<string>(
                name: "Cuisine",
                table: "Stalls",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Reviews",
                keyColumn: "Id",
                keyValue: 1,
                column: "Comment",
                value: "Crispy tocino and garlic rice!");

            migrationBuilder.UpdateData(
                table: "Reviews",
                keyColumn: "Id",
                keyValue: 2,
                column: "Comment",
                value: "Solid breakfast combo.");

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 1,
                column: "Cuisine",
                value: "Filipino");

            migrationBuilder.UpdateData(
                table: "Stalls",
                keyColumn: "Id",
                keyValue: 2,
                column: "Cuisine",
                value: "Burgers & Sandwiches");
        }
    }
}
