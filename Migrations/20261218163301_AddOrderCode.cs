using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DishFinder.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OrderCode",
                table: "Orders",
                type: "nvarchar(6)",
                maxLength: 6,
                nullable: true);

            // Backfill existing orders with unique 6-char codes (3 uppercase letters + 3 digits, e.g. GSN482)
            migrationBuilder.Sql(@"
                DECLARE @id int;
                DECLARE @code nvarchar(6);
                DECLARE @letters varchar(26) = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ';
                DECLARE @digits varchar(10) = '0123456789';

                WHILE EXISTS (SELECT 1 FROM [Orders] WHERE [OrderCode] IS NULL)
                BEGIN
                    SELECT TOP (1) @id = [Id] FROM [Orders] WHERE [OrderCode] IS NULL ORDER BY [Id];
                    WHILE 1 = 1
                    BEGIN
                        SET @code =
                            SUBSTRING(@letters, 1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 26), 1) +
                            SUBSTRING(@letters, 1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 26), 1) +
                            SUBSTRING(@letters, 1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 26), 1) +
                            SUBSTRING(@digits,  1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 10), 1) +
                            SUBSTRING(@digits,  1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 10), 1) +
                            SUBSTRING(@digits,  1 + CONVERT(int, ABS(CONVERT(bigint, CHECKSUM(NEWID()))) % 10), 1);
                        IF NOT EXISTS (SELECT 1 FROM [Orders] WHERE [OrderCode] = @code)
                            BREAK;
                    END
                    UPDATE [Orders] SET [OrderCode] = @code WHERE [Id] = @id;
                END
            ");

            migrationBuilder.AlterColumn<string>(
                name: "OrderCode",
                table: "Orders",
                type: "nvarchar(6)",
                maxLength: 6,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(6)",
                oldMaxLength: 6,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderCode",
                table: "Orders",
                column: "OrderCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderCode",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "OrderCode",
                table: "Orders");
        }
    }
}
