using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class NestedAssemblies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssemblyChildren",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    ChildAssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyChildren", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyChildren_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssemblyChildren_Assemblies_ChildAssemblyId",
                        column: x => x.ChildAssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SystemTypeAssemblies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SystemTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemTypeAssemblies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SystemTypeAssemblies_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SystemTypeAssemblies_SystemTypes_SystemTypeId",
                        column: x => x.SystemTypeId,
                        principalTable: "SystemTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyChildren_AssemblyId",
                table: "AssemblyChildren",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyChildren_ChildAssemblyId",
                table: "AssemblyChildren",
                column: "ChildAssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemTypeAssemblies_AssemblyId",
                table: "SystemTypeAssemblies",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemTypeAssemblies_SystemTypeId",
                table: "SystemTypeAssemblies",
                column: "SystemTypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssemblyChildren");

            migrationBuilder.DropTable(
                name: "SystemTypeAssemblies");
        }
    }
}
