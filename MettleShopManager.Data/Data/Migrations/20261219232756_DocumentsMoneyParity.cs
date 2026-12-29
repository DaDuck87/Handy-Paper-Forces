using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentsMoneyParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Documents SET Status = 'Approved' WHERE Type = 'Estimate' AND Status = 'Accepted';");

            migrationBuilder.AddColumn<bool>(
                name: "AttachReceiptToInvoice",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "BilledPrice",
                table: "Expenses",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "Markup",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "Expenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PurchaseOrderId",
                table: "Expenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reference",
                table: "Expenses",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CustomerCompany",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CustomerContact",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "DepositPct",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "ProjectId",
                table: "Documents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceEstimateId",
                table: "Documents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxOption",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "No Tax");

            migrationBuilder.AddColumn<decimal>(
                name: "TaxRate",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "WorkOrderId",
                table: "Documents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_ProjectId",
                table: "Expenses",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_PurchaseOrderId",
                table: "Expenses",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_ProjectId",
                table: "Documents",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_WorkOrderId",
                table: "Documents",
                column: "WorkOrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_Projects_ProjectId",
                table: "Documents",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_WorkOrders_WorkOrderId",
                table: "Documents",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Projects_ProjectId",
                table: "Expenses",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_PurchaseOrders_PurchaseOrderId",
                table: "Expenses",
                column: "PurchaseOrderId",
                principalTable: "PurchaseOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_Projects_ProjectId",
                table: "Documents");

            migrationBuilder.DropForeignKey(
                name: "FK_Documents_WorkOrders_WorkOrderId",
                table: "Documents");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Projects_ProjectId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_PurchaseOrders_PurchaseOrderId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_ProjectId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_PurchaseOrderId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_Documents_ProjectId",
                table: "Documents");

            migrationBuilder.DropIndex(
                name: "IX_Documents_WorkOrderId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "AttachReceiptToInvoice",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "BilledPrice",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "Markup",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "PurchaseOrderId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "Reference",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "CustomerCompany",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "CustomerContact",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "DepositPct",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "SourceEstimateId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "TaxOption",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "TaxRate",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "WorkOrderId",
                table: "Documents");
        }
    }
}
