using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class AddStallCuisineAndReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Cuisine",
                table: "Stalls",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MenuItemId = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviews_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalTable: "MenuItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Reviews",
                columns: new[] { "Id", "Comment", "CreatedAt", "MenuItemId", "Rating", "UserId" },
                values: new object[,]
                {
                    { 1, "Crispy tocino and garlic rice!", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, 5, null },
                    { 2, "Solid breakfast combo.", new DateTime(2026, 12, 1, 1, 0, 0, 0, DateTimeKind.Utc), 2, 4, null }
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_MenuItemId",
                table: "Reviews",
                column: "MenuItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Reviews");

            migrationBuilder.DropColumn(
                name: "Cuisine",
                table: "Stalls");
        }
    }
}
