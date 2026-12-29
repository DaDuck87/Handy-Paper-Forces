using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class TimeChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TimeChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    EntryId = table.Column<int>(type: "INTEGER", nullable: true),
                    OldEmployeeId = table.Column<int>(type: "INTEGER", nullable: true),
                    OldEmployee = table.Column<string>(type: "TEXT", nullable: false),
                    OldClockIn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    OldClockOut = table.Column<DateTime>(type: "TEXT", nullable: true),
                    OldManualHours = table.Column<decimal>(type: "TEXT", nullable: true),
                    OldWorkOrderId = table.Column<int>(type: "INTEGER", nullable: true),
                    OldProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    OldJob = table.Column<string>(type: "TEXT", nullable: false),
                    OldNotes = table.Column<string>(type: "TEXT", nullable: false),
                    NewEmployeeId = table.Column<int>(type: "INTEGER", nullable: true),
                    NewEmployee = table.Column<string>(type: "TEXT", nullable: false),
                    NewClockIn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NewClockOut = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NewManualHours = table.Column<decimal>(type: "TEXT", nullable: true),
                    NewWorkOrderId = table.Column<int>(type: "INTEGER", nullable: true),
                    NewProjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    NewJob = table.Column<string>(type: "TEXT", nullable: false),
                    NewNotes = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RequestedByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestedBy = table.Column<string>(type: "TEXT", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DecidedByUserId = table.Column<int>(type: "INTEGER", nullable: true),
                    DecidedBy = table.Column<string>(type: "TEXT", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DecisionNote = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeChanges", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeChanges_EntryId",
                table: "TimeChanges",
                column: "EntryId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeChanges_Status",
                table: "TimeChanges",
                column: "Status");

            // Roles that already run payroll are the financial team: they get the new Time Approvals page.
            migrationBuilder.Sql("UPDATE AppRoles SET Pages = Pages || ',timeapprovals' WHERE Name <> 'Admin' AND ',' || REPLACE(Pages, ' ', '') || ',' LIKE '%,payrollruns,%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE AppRoles SET Pages = REPLACE(Pages, ',timeapprovals', '');");

            migrationBuilder.DropTable(
                name: "TimeChanges");
        }
    }
}
