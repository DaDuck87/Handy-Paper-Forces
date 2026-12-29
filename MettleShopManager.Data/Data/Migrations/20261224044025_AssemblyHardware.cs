using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssemblyHardware : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssemblyHardware",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    PartId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyHardware", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyHardware_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssemblyHardware_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectHardware",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectAssemblyId = table.Column<int>(type: "INTEGER", nullable: true),
                    PartId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Unit = table.Column<string>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectHardware", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectHardware_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectHardware_ProjectAssemblies_ProjectAssemblyId",
                        column: x => x.ProjectAssemblyId,
                        principalTable: "ProjectAssemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectHardware_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyHardware_AssemblyId",
                table: "AssemblyHardware",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyHardware_PartId",
                table: "AssemblyHardware",
                column: "PartId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHardware_PartId",
                table: "ProjectHardware",
                column: "PartId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHardware_ProjectAssemblyId",
                table: "ProjectHardware",
                column: "ProjectAssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectHardware_ProjectId",
                table: "ProjectHardware",
                column: "ProjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssemblyHardware");

            migrationBuilder.DropTable(
                name: "ProjectHardware");
        }
    }
}
