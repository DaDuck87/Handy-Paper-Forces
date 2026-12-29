using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChangeOrdersAndProgressBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "RetainagePct",
                table: "Projects",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "BillingSnapshot",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "BillingLineId",
                table: "DocItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChangeOrderId",
                table: "DocItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRetainage",
                table: "DocItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ChangeOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    ChangedBy = table.Column<string>(type: "TEXT", nullable: false),
                    ChangedSession = table.Column<string>(type: "TEXT", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Number = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExtraDays = table.Column<int>(type: "INTEGER", nullable: false),
                    MarkupPct = table.Column<decimal>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    ApprovedBy = table.Column<string>(type: "TEXT", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovalMethod = table.Column<string>(type: "TEXT", nullable: false),
                    ApprovalReference = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedBy = table.Column<string>(type: "TEXT", nullable: false),
                    SignatureImage = table.Column<byte[]>(type: "BLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChangeOrders_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectBillingLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBillingLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectBillingLines_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChangeOrderItem",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ChangeOrderId = table.Column<int>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Category = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Qty = table.Column<decimal>(type: "TEXT", nullable: false),
                    Unit = table.Column<string>(type: "TEXT", nullable: false),
                    UnitCost = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeOrderItem", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChangeOrderItem_ChangeOrders_ChangeOrderId",
                        column: x => x.ChangeOrderId,
                        principalTable: "ChangeOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocItems_BillingLineId",
                table: "DocItems",
                column: "BillingLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DocItems_ChangeOrderId",
                table: "DocItems",
                column: "ChangeOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeOrderItem_ChangeOrderId",
                table: "ChangeOrderItem",
                column: "ChangeOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeOrders_ProjectId",
                table: "ChangeOrders",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBillingLines_ProjectId",
                table: "ProjectBillingLines",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_DocItems_ChangeOrders_ChangeOrderId",
                table: "DocItems",
                column: "ChangeOrderId",
                principalTable: "ChangeOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_DocItems_ProjectBillingLines_BillingLineId",
                table: "DocItems",
                column: "BillingLineId",
                principalTable: "ProjectBillingLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Roles that price work for customers get the new Change Orders page.
            migrationBuilder.Sql("UPDATE AppRoles SET Pages = Pages || ',changeorders' WHERE Name <> 'Admin' AND ',' || REPLACE(Pages, ' ', '') || ',' LIKE '%,estimates,%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE AppRoles SET Pages = REPLACE(Pages, ',changeorders', '');");

            migrationBuilder.DropForeignKey(
                name: "FK_DocItems_ChangeOrders_ChangeOrderId",
                table: "DocItems");

            migrationBuilder.DropForeignKey(
                name: "FK_DocItems_ProjectBillingLines_BillingLineId",
                table: "DocItems");

            migrationBuilder.DropTable(
                name: "ChangeOrderItem");

            migrationBuilder.DropTable(
                name: "ProjectBillingLines");

            migrationBuilder.DropTable(
                name: "ChangeOrders");

            migrationBuilder.DropIndex(
                name: "IX_DocItems_BillingLineId",
                table: "DocItems");

            migrationBuilder.DropIndex(
                name: "IX_DocItems_ChangeOrderId",
                table: "DocItems");

            migrationBuilder.DropColumn(
                name: "RetainagePct",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "BillingSnapshot",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "BillingLineId",
                table: "DocItems");

            migrationBuilder.DropColumn(
                name: "ChangeOrderId",
                table: "DocItems");

            migrationBuilder.DropColumn(
                name: "IsRetainage",
                table: "DocItems");
        }
    }
}
