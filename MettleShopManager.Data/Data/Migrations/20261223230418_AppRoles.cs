using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class AppRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppRoles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Pages = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRoles", x => x.Id);
                });
        
            // Built-in roles: Admin opens everything; Standard opens what a standard user could before roles existed.
            migrationBuilder.Sql("INSERT INTO AppRoles (Name, Pages, Notes) VALUES ('Admin', '', 'Built in: every page and every admin action.');");
            migrationBuilder.Sql("INSERT INTO AppRoles (Name, Pages, Notes) VALUES ('Standard', 'clients,estimates,invoices,documents,recurring,rfqs,rfis,projects,schedule,workorders,calendar,vendors,purchaseorders,parts,houseparts,stock,reservations,components,assemblies,systemtypes,timeestimates,financeoverview,expenses,araging,payrollruns,mileage,jobprofit,reports,accountantreport,report1099,employees,timeclock,settings,search', 'Every page except user accounts.');");
            // Any other role name already on a user gets a role with the same pages as Standard.
            migrationBuilder.Sql("INSERT INTO AppRoles (Name, Pages, Notes) SELECT DISTINCT Role, 'clients,estimates,invoices,documents,recurring,rfqs,rfis,projects,schedule,workorders,calendar,vendors,purchaseorders,parts,houseparts,stock,reservations,components,assemblies,systemtypes,timeestimates,financeoverview,expenses,araging,payrollruns,mileage,jobprofit,reports,accountantreport,report1099,employees,timeclock,settings,search', '' FROM Users WHERE Role NOT IN ('Admin', 'Standard') AND Role <> '';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppRoles");
        }
    }
}
