using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class DataSafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "WorkOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "WorkOrders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Vendors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Vendors",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Vendors",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Vendors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "TimeEstimates",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "TimeEstimates",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Rfqs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Rfqs",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Rfqs",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Rfqs",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Rfis",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Rfis",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Rfis",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Rfis",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "PurchaseOrders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Projects",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Projects",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Projects",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Projects",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "PayrollRuns",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "PayrollRuns",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "PayrollRuns",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "PayrollRuns",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Parts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Parts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Parts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "HouseParts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "HouseParts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "HouseParts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "HouseParts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Expenses",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Expenses",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Employees",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Employees",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Documents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ChangedAt",
                table: "Clients",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Clients",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ChangedSession",
                table: "Clients",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Clients",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Backorders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PartId = table.Column<int>(type: "INTEGER", nullable: true),
                    HousePartId = table.Column<int>(type: "INTEGER", nullable: true),
                    Qty = table.Column<decimal>(type: "TEXT", nullable: false),
                    OriginalQty = table.Column<decimal>(type: "TEXT", nullable: false),
                    Location = table.Column<string>(type: "TEXT", nullable: false),
                    Reference = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    User = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    ClosedDate = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Backorders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Backorders_HouseParts_HousePartId",
                        column: x => x.HousePartId,
                        principalTable: "HouseParts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Backorders_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Backorders_HousePartId",
                table: "Backorders",
                column: "HousePartId");

            migrationBuilder.CreateIndex(
                name: "IX_Backorders_PartId",
                table: "Backorders",
                column: "PartId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Backorders");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "TimeEstimates");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Rfqs");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Rfqs");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Rfqs");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Rfqs");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Rfis");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Rfis");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Rfis");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Rfis");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "ChangedSession",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Clients");
        }
    }
}
