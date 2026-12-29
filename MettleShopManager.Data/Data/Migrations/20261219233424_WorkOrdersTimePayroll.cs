using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class WorkOrdersTimePayroll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE WorkOrders SET Status = 'New' WHERE Status = 'Open';");

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedOn",
                table: "WorkOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedHours",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "MakeHousePartId",
                table: "WorkOrders",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MakeQty",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "MakeReceived",
                table: "WorkOrders",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Materials",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "WorkOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<byte[]>(
                name: "SignatureImage",
                table: "WorkOrders",
                type: "BLOB",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SignedOn",
                table: "WorkOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ManualHours",
                table: "TimeClockEntries",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "TimeClockEntries",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkOrderId",
                table: "TimeClockEntries",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FlatPay",
                table: "PayrollRunItems",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "WithholdingPct",
                table: "PayrollRunItems",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "From",
                table: "MileageEntries",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "To",
                table: "MileageEntries",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "CostRate",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactName",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactPhone",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "HireDate",
                table: "Employees",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayType",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "Hourly");

            migrationBuilder.AddColumn<string>(
                name: "Position",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "SalaryPerPeriod",
                table: "Employees",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "WorkOrderPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    WorkOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    RelativePath = table.Column<string>(type: "TEXT", nullable: false),
                    Caption = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkOrderPhotos_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkOrderTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    WorkOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", nullable: false),
                    Done = table.Column<bool>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkOrderTasks_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_MakeHousePartId",
                table: "WorkOrders",
                column: "MakeHousePartId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeClockEntries_ProjectId",
                table: "TimeClockEntries",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeClockEntries_WorkOrderId",
                table: "TimeClockEntries",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderPhotos_WorkOrderId",
                table: "WorkOrderPhotos",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderTasks_WorkOrderId",
                table: "WorkOrderTasks",
                column: "WorkOrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_Projects_ProjectId",
                table: "TimeClockEntries",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_WorkOrders_WorkOrderId",
                table: "TimeClockEntries",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_HouseParts_MakeHousePartId",
                table: "WorkOrders",
                column: "MakeHousePartId",
                principalTable: "HouseParts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_Projects_ProjectId",
                table: "TimeClockEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_WorkOrders_WorkOrderId",
                table: "TimeClockEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_HouseParts_MakeHousePartId",
                table: "WorkOrders");

            migrationBuilder.DropTable(
                name: "WorkOrderPhotos");

            migrationBuilder.DropTable(
                name: "WorkOrderTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_MakeHousePartId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_TimeClockEntries_ProjectId",
                table: "TimeClockEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeClockEntries_WorkOrderId",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "CompletedOn",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "EstimatedHours",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "MakeHousePartId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "MakeQty",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "MakeReceived",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "Materials",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "SignatureImage",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "SignedOn",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ManualHours",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "WorkOrderId",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "FlatPay",
                table: "PayrollRunItems");

            migrationBuilder.DropColumn(
                name: "WithholdingPct",
                table: "PayrollRunItems");

            migrationBuilder.DropColumn(
                name: "From",
                table: "MileageEntries");

            migrationBuilder.DropColumn(
                name: "To",
                table: "MileageEntries");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CostRate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EmergencyContactName",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EmergencyContactPhone",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "HireDate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "PayType",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "Position",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "SalaryPerPeriod",
                table: "Employees");
        }
    }
}
