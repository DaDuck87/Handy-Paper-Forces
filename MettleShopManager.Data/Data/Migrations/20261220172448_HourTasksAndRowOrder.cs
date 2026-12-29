using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class HourTasksAndRowOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DurationHours",
                table: "ProjectTasks",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DurationHours",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "ProjectTasks");
        }
    }
}
