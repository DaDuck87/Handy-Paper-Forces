using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class SystemTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CalculatedHours",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ExcludedComponentIds",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "Height",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 168m);

            migrationBuilder.AddColumn<decimal>(
                name: "MultDouble",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 2m);

            migrationBuilder.AddColumn<decimal>(
                name: "MultSingle",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "MultTriple",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 3m);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "TimeEstimates",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QtyDouble",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "QtySingle",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "QtyTriple",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ShopHours",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddColumn<decimal>(
                name: "Structures",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "SystemTypeId",
                table: "TimeEstimates",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UseSystemCalculator",
                table: "TimeEstimates",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "Width",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 96m);

            migrationBuilder.AddColumn<decimal>(
                name: "Workers",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<bool>(
                name: "OversizeOnly",
                table: "FabricationComponents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "QtyPer",
                table: "FabricationComponents",
                type: "TEXT",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "ScalesBy",
                table: "FabricationComponents",
                type: "TEXT",
                nullable: false,
                defaultValue: "Manual only");

            migrationBuilder.AddColumn<bool>(
                name: "StructuresOnly",
                table: "FabricationComponents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SystemTypeId",
                table: "FabricationComponents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SystemsSeeded",
                table: "Companies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SystemTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    Width = table.Column<decimal>(type: "TEXT", nullable: false),
                    Height = table.Column<decimal>(type: "TEXT", nullable: false),
                    MultSingle = table.Column<decimal>(type: "TEXT", nullable: false),
                    MultDouble = table.Column<decimal>(type: "TEXT", nullable: false),
                    MultTriple = table.Column<decimal>(type: "TEXT", nullable: false),
                    QtySingle = table.Column<decimal>(type: "TEXT", nullable: false),
                    QtyDouble = table.Column<decimal>(type: "TEXT", nullable: false),
                    QtyTriple = table.Column<decimal>(type: "TEXT", nullable: false),
                    Structures = table.Column<decimal>(type: "TEXT", nullable: false),
                    ShopHours = table.Column<decimal>(type: "TEXT", nullable: false),
                    Workers = table.Column<decimal>(type: "TEXT", nullable: false),
                    ExcludedComponentIds = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemTypes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeEstimates_ProjectId",
                table: "TimeEstimates",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEstimates_SystemTypeId",
                table: "TimeEstimates",
                column: "SystemTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_FabricationComponents_SystemTypeId",
                table: "FabricationComponents",
                column: "SystemTypeId");

            migrationBuilder.AddForeignKey(
                name: "FK_FabricationComponents_SystemTypes_SystemTypeId",
                table: "FabricationComponents",
                column: "SystemTypeId",
                principalTable: "SystemTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TimeEstimates_Projects_ProjectId",
                table: "TimeEstimates",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TimeEstimates_SystemTypes_SystemTypeId",
                table: "TimeEstimates",
                column: "SystemTypeId",
                principalTable: "SystemTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FabricationComponents_SystemTypes_SystemTypeId",
                table: "FabricationComponents");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeEstimates_Projects_ProjectId",
                table: "TimeEstimates");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeEstimates_SystemTypes_SystemTypeId",
                table: "TimeEstimates");

            migrationBuilder.DropTable(
                name: "SystemTypes");

            migrationBuilder.DropIndex(
                name: "IX_TimeEstimates_ProjectId",
                table: "TimeEstimates");

            migrationBuilder.DropIndex(
                name: "IX_TimeEstimates_SystemTypeId",
                table: "TimeEstimates");

            migrationBuilder.DropIndex(
                name: "IX_FabricationComponents_SystemTypeId",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "CalculatedHours",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ExcludedComponentIds",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "Height",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "MultDouble",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "MultSingle",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "MultTriple",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "QtyDouble",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "QtySingle",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "QtyTriple",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ShopHours",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "Structures",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "SystemTypeId",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "UseSystemCalculator",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "Width",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "Workers",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "OversizeOnly",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "QtyPer",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "ScalesBy",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "StructuresOnly",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "SystemTypeId",
                table: "FabricationComponents");

            migrationBuilder.DropColumn(
                name: "SystemsSeeded",
                table: "Companies");
        }
    }
}
