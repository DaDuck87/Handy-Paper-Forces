using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class ManufacturingTimeEstimator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FabricationComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Group = table.Column<string>(type: "TEXT", nullable: false),
                    Style = table.Column<string>(type: "TEXT", nullable: false),
                    MinutesPerUnit = table.Column<decimal>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FabricationComponents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TimeEstimates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: true),
                    LaborRatePerHour = table.Column<decimal>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeEstimates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimeEstimates_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TimeEstimateItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TimeEstimateId = table.Column<int>(type: "INTEGER", nullable: false),
                    ComponentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Group = table.Column<string>(type: "TEXT", nullable: false),
                    Style = table.Column<string>(type: "TEXT", nullable: false),
                    MinutesPerUnit = table.Column<decimal>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeEstimateItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimeEstimateItems_FabricationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "FabricationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TimeEstimateItems_TimeEstimates_TimeEstimateId",
                        column: x => x.TimeEstimateId,
                        principalTable: "TimeEstimates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeEstimateItems_ComponentId",
                table: "TimeEstimateItems",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEstimateItems_TimeEstimateId",
                table: "TimeEstimateItems",
                column: "TimeEstimateId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEstimates_ClientId",
                table: "TimeEstimates",
                column: "ClientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimeEstimateItems");

            migrationBuilder.DropTable(
                name: "FabricationComponents");

            migrationBuilder.DropTable(
                name: "TimeEstimates");
        }
    }
}
