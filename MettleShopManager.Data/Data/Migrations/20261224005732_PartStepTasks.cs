using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartStepTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProjectComponentId",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceComponentId",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SourcePieces",
                table: "ProjectTasks",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "SourceStep",
                table: "ProjectTasks",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTasks_ProjectComponentId",
                table: "ProjectTasks",
                column: "ProjectComponentId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectTasks_ProjectComponents_ProjectComponentId",
                table: "ProjectTasks",
                column: "ProjectComponentId",
                principalTable: "ProjectComponents",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectTasks_ProjectComponents_ProjectComponentId",
                table: "ProjectTasks");

            migrationBuilder.DropIndex(
                name: "IX_ProjectTasks_ProjectComponentId",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "ProjectComponentId",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "SourceComponentId",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "SourcePieces",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "SourceStep",
                table: "ProjectTasks");
        }
    }
}
