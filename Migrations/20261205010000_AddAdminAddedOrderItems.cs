using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RestaurantQR.Data;

#nullable disable

namespace RestaurantQR.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261205010000_AddAdminAddedOrderItems")]
    public partial class AddAdminAddedOrderItems : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AddedByAdmin",
                table: "TDA_OrderItems",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "AddedByAdmin", table: "TDA_OrderItems");
        }
    }
}