using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class AddMenuItemImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Guard ImageUrl in case a teammate's DB already has it from the picture-property branch
            migrationBuilder.Sql(
                """
                IF COL_LENGTH(N'dbo.MenuItems', N'ImageUrl') IS NULL
                    ALTER TABLE [MenuItems] ADD [ImageUrl] nvarchar(500) NULL;
                ELSE
                    ALTER TABLE [MenuItems] ALTER COLUMN [ImageUrl] nvarchar(500) NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF COL_LENGTH(N'dbo.MenuItems', N'ImageUrl') IS NOT NULL
                    ALTER TABLE [MenuItems] DROP COLUMN [ImageUrl];
                """);
        }
    }
}
