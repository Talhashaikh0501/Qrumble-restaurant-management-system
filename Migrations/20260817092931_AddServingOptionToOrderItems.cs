using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantQR.Migrations
{
    /// <inheritdoc />
    public partial class AddServingOptionToOrderItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MenuItemOptionId",
                table: "QRU_OrderItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptionName",
                table: "QRU_OrderItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QRU_OrderItems_MenuItemOptionId",
                table: "QRU_OrderItems",
                column: "MenuItemOptionId");

            migrationBuilder.AddForeignKey(
                name: "FK_QRU_OrderItems_QRU_MenuItemOptions_MenuItemOptionId",
                table: "QRU_OrderItems",
                column: "MenuItemOptionId",
                principalTable: "QRU_MenuItemOptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QRU_OrderItems_QRU_MenuItemOptions_MenuItemOptionId",
                table: "QRU_OrderItems");

            migrationBuilder.DropIndex(
                name: "IX_QRU_OrderItems_MenuItemOptionId",
                table: "QRU_OrderItems");

            migrationBuilder.DropColumn(
                name: "MenuItemOptionId",
                table: "QRU_OrderItems");

            migrationBuilder.DropColumn(
                name: "OptionName",
                table: "QRU_OrderItems");
        }
    }
}
