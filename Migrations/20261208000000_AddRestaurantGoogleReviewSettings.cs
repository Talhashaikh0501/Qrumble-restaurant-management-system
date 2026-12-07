using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RestaurantQR.Data;

#nullable disable

namespace RestaurantQR.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261208000000_AddRestaurantGoogleReviewSettings")]
    public partial class AddRestaurantGoogleReviewSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "GoogleReviewEnabled",
                table: "TDA_Restaurants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GoogleReviewUrl",
                table: "TDA_Restaurants",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "GoogleReviewEnabled", table: "TDA_Restaurants");
            migrationBuilder.DropColumn(name: "GoogleReviewUrl", table: "TDA_Restaurants");
        }
    }
}