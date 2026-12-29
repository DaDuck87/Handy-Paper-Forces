using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class DashboardBanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BannerHidden",
                table: "Companies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BannerLabel",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "BannerLine1",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "BannerLine2",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "BannerSubtitle",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BannerHidden",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BannerLabel",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BannerLine1",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BannerLine2",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BannerSubtitle",
                table: "Companies");
        }
    }
}
