using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class PurchasingInventoryParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Approved",
                table: "Vendors",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Vendors",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "LeadDays",
                table: "Vendors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Quality",
                table: "Vendors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Terms",
                table: "Vendors",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveryDate",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReceivedDate",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Shipping",
                table: "PurchaseOrders",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "QtyReceived",
                table: "PurchaseOrderItems",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "LeadDays",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "LotTracked",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PartType",
                table: "Parts",
                type: "TEXT",
                nullable: false,
                defaultValue: "Buy");

            migrationBuilder.AddColumn<string>(
                name: "Revision",
                table: "Parts",
                type: "TEXT",
                nullable: false,
                defaultValue: "A");

            migrationBuilder.AddColumn<decimal>(
                name: "SafetyStock",
                table: "Parts",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Location",
                table: "InventoryTransactions",
                type: "TEXT",
                nullable: false,
                defaultValue: "MAIN");

            migrationBuilder.AddColumn<int>(
                name: "PurchaseOrderId",
                table: "InventoryTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "InventoryTransactions",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "User",
                table: "InventoryTransactions",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "HouseParts",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Instructions",
                table: "HouseParts",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "LeadDays",
                table: "HouseParts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Revision",
                table: "HouseParts",
                type: "TEXT",
                nullable: false,
                defaultValue: "A");

            migrationBuilder.AddColumn<decimal>(
                name: "SafetyStock",
                table: "HouseParts",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "BomItems",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Reference",
                table: "BomItems",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "ScrapPct",
                table: "BomItems",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "PartDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartId = table.Column<int>(type: "INTEGER", nullable: true),
                    HousePartId = table.Column<int>(type: "INTEGER", nullable: true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Revision = table.Column<string>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    RelativePath = table.Column<string>(type: "TEXT", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AddedBy = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartDocuments_HouseParts_HousePartId",
                        column: x => x.HousePartId,
                        principalTable: "HouseParts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PartDocuments_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_PurchaseOrderId",
                table: "InventoryTransactions",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PartDocuments_HousePartId",
                table: "PartDocuments",
                column: "HousePartId");

            migrationBuilder.CreateIndex(
                name: "IX_PartDocuments_PartId",
                table: "PartDocuments",
                column: "PartId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransactions_PurchaseOrders_PurchaseOrderId",
                table: "InventoryTransactions",
                column: "PurchaseOrderId",
                principalTable: "PurchaseOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
            migrationBuilder.Sql("UPDATE PurchaseOrderItems SET QtyReceived = Qty WHERE PurchaseOrderId IN (SELECT Id FROM PurchaseOrders WHERE Status = 'Received');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransactions_PurchaseOrders_PurchaseOrderId",
                table: "InventoryTransactions");

            migrationBuilder.DropTable(
                name: "PartDocuments");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_PurchaseOrderId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "Approved",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "LeadDays",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "Quality",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "Terms",
                table: "Vendors");

            migrationBuilder.DropColumn(
                name: "DeliveryDate",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ReceivedDate",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "Shipping",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "QtyReceived",
                table: "PurchaseOrderItems");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "LeadDays",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "LotTracked",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "PartType",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "SafetyStock",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Location",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "PurchaseOrderId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "User",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "Instructions",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "LeadDays",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "SafetyStock",
                table: "HouseParts");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "BomItems");

            migrationBuilder.DropColumn(
                name: "Reference",
                table: "BomItems");

            migrationBuilder.DropColumn(
                name: "ScrapPct",
                table: "BomItems");
        }
    }
}
