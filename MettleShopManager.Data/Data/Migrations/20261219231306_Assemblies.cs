using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class Assemblies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProjectAssemblyId",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Assemblies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assemblies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssemblyComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyComponents_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssemblyComponents_FabricationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "FabricationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssemblyTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    HoursPerAssembly = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyTasks_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectAssemblies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    AssemblyId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectAssemblies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectAssemblies_Assemblies_AssemblyId",
                        column: x => x.AssemblyId,
                        principalTable: "Assemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectAssemblies_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectAssemblyId = table.Column<int>(type: "INTEGER", nullable: true),
                    ComponentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Group = table.Column<string>(type: "TEXT", nullable: false),
                    Style = table.Column<string>(type: "TEXT", nullable: false),
                    MinutesPerUnit = table.Column<decimal>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectComponents_FabricationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "FabricationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectComponents_ProjectAssemblies_ProjectAssemblyId",
                        column: x => x.ProjectAssemblyId,
                        principalTable: "ProjectAssemblies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ProjectComponents_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTasks_ProjectAssemblyId",
                table: "ProjectTasks",
                column: "ProjectAssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyComponents_AssemblyId",
                table: "AssemblyComponents",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyComponents_ComponentId",
                table: "AssemblyComponents",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyTasks_AssemblyId",
                table: "AssemblyTasks",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectAssemblies_AssemblyId",
                table: "ProjectAssemblies",
                column: "AssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectAssemblies_ProjectId",
                table: "ProjectAssemblies",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectComponents_ComponentId",
                table: "ProjectComponents",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectComponents_ProjectAssemblyId",
                table: "ProjectComponents",
                column: "ProjectAssemblyId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectComponents_ProjectId",
                table: "ProjectComponents",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectTasks_ProjectAssemblies_ProjectAssemblyId",
                table: "ProjectTasks",
                column: "ProjectAssemblyId",
                principalTable: "ProjectAssemblies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectTasks_ProjectAssemblies_ProjectAssemblyId",
                table: "ProjectTasks");

            migrationBuilder.DropTable(
                name: "AssemblyComponents");

            migrationBuilder.DropTable(
                name: "AssemblyTasks");

            migrationBuilder.DropTable(
                name: "ProjectComponents");

            migrationBuilder.DropTable(
                name: "ProjectAssemblies");

            migrationBuilder.DropTable(
                name: "Assemblies");

            migrationBuilder.DropIndex(
                name: "IX_ProjectTasks_ProjectAssemblyId",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "ProjectAssemblyId",
                table: "ProjectTasks");
        }
    }
}
