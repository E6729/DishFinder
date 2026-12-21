using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSampleSeedData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Delete only rows still matching the original sample seed data and unreferenced by orders
            migrationBuilder.Sql(@"
                DELETE FROM [Reviews]
                WHERE [Id] IN (1, 2)
                  AND [UserId] IS NULL
                  AND [MenuItemId] = 2;

                DELETE FROM [MenuItems]
                WHERE (([Id] = 1 AND [Name] = N'Giant Burger') OR ([Id] = 2 AND [Name] = N'Tosilog'))
                  AND NOT EXISTS (SELECT 1 FROM [OrderItems] oi WHERE oi.[MenuItemId] = [MenuItems].[Id])
                  AND NOT EXISTS (SELECT 1 FROM [Reviews] r WHERE r.[MenuItemId] = [MenuItems].[Id]);

                DELETE FROM [Stalls]
                WHERE (([Id] = 1 AND [Name] = N'Taste of Lagoon') OR ([Id] = 2 AND [Name] = N'Unang Kagat Tinapay Agad'))
                  AND NOT EXISTS (SELECT 1 FROM [Orders] o WHERE o.[StallId] = [Stalls].[Id])
                  AND NOT EXISTS (SELECT 1 FROM [MenuItems] m WHERE m.[StallId] = [Stalls].[Id]);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Stalls",
                columns: new[] { "Id", "ClosingTime", "CuisineId", "Description", "ImageUrl", "IsActive", "Location", "Name", "OpeningTime", "OperatingDays", "OwnerId", "StallNumber" },
                values: new object[,]
                {
                    { 1, null, 3, "Filipino Breakfast Favorites!", null, true, "Near Lagoon Entrance", "Taste of Lagoon", null, null, null, "1" },
                    { 2, null, 5, "Tasty Burgers and Sandwiches", null, true, "Near Main Bldg.", "Unang Kagat Tinapay Agad", null, null, null, null }
                });

            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "Description", "ImageUrl", "IsAvailable", "Name", "Price", "StallId" },
                values: new object[,]
                {
                    { 1, "Big ahh Burger", null, true, "Giant Burger", 40m, 2 },
                    { 2, "A classic Filipino especialty", null, true, "Tosilog", 50m, 1 }
                });

            migrationBuilder.InsertData(
                table: "Reviews",
                columns: new[] { "Id", "Comment", "CreatedAt", "MenuItemId", "Rating", "StallId", "UserId" },
                values: new object[,]
                {
                    { 1, "yummy", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, 5, 1, null },
                    { 2, "solid alumsal", new DateTime(2026, 12, 1, 1, 0, 0, 0, DateTimeKind.Utc), 2, 4, 1, null }
                });
        }
    }
}
