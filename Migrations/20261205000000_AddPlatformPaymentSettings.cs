using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RestaurantQR.Data;

#nullable disable

namespace RestaurantQR.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261205000000_AddPlatformPaymentSettings")]
    public partial class AddPlatformPaymentSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TDA_PlatformPaymentSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                    UpiQrImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_TDA_PlatformPaymentSettings", x => x.Id));

            migrationBuilder.InsertData(
                table: "TDA_PlatformPaymentSettings",
                columns: new[] { "Id", "UpiQrImagePath", "UpdatedAt" },
                values: new object[] { 1, null, new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc) });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TDA_PlatformPaymentSettings");
        }
    }
}