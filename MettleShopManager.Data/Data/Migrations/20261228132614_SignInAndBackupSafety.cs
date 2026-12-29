using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class SignInAndBackupSafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BackupKey",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "BackupPc",
                table: "Companies",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastAutoBackupAt",
                table: "Companies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RememberedSignIns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    TokenHash = table.Column<string>(type: "TEXT", nullable: false),
                    Pc = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RememberedSignIns", x => x.Id);
                });

            // Standard no longer starts with pay, payroll and tax ID pages. Only a Standard role nobody has
            // changed is updated; one an Admin has set up is left as it is.
            migrationBuilder.Sql("UPDATE AppRoles SET Pages = 'clients,estimates,invoices,documents,recurring,rfqs,rfis,projects,schedule,workorders,calendar,vendors,purchaseorders,parts,houseparts,stock,reservations,components,assemblies,systemtypes,timeestimates,financeoverview,expenses,araging,mileage,jobprofit,reports,accountantreport,timeclock,settings,search', Notes = 'Every page except user accounts, employees, payroll and the 1099 report.' WHERE Name = 'Standard' AND Pages = 'clients,estimates,invoices,documents,recurring,rfqs,rfis,projects,schedule,workorders,calendar,vendors,purchaseorders,parts,houseparts,stock,reservations,components,assemblies,systemtypes,timeestimates,financeoverview,expenses,araging,payrollruns,mileage,jobprofit,reports,accountantreport,report1099,employees,timeclock,settings,search';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RememberedSignIns");

            migrationBuilder.DropColumn(
                name: "BackupKey",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BackupPc",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "LastAutoBackupAt",
                table: "Companies");
        }
    }
}
