using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class ShopPlanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActualFinish",
                table: "ProjectTasks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LockedDate",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Workers",
                table: "Projects",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            // Truck loading and everything after it (travel, install) keep their dates.
            migrationBuilder.Sql(@"
WITH RECURSIVE locked(Id) AS (
    SELECT Id FROM ProjectTasks WHERE lower(replace(Name, ' ', '')) LIKE '%loadtruck%' AND IsPhase = 0
    UNION
    SELECT t.Id FROM ProjectTasks t JOIN locked l ON t.DependsOnTaskId = l.Id
)
UPDATE ProjectTasks SET LockedDate = 1 WHERE IsPhase = 0 AND Id IN (SELECT Id FROM locked);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActualFinish",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "LockedDate",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "Workers",
                table: "Projects");
        }
    }
}
