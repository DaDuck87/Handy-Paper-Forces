using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MettleShopManager.Data.Migrations
{
    /// <inheritdoc />
    public partial class ComponentOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ComponentOperations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ComponentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Step = table.Column<string>(type: "TEXT", nullable: false),
                    MinutesPerPiece = table.Column<decimal>(type: "TEXT", nullable: false),
                    SharePercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComponentOperations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComponentOperations_FabricationComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "FabricationComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComponentOperations_ComponentId",
                table: "ComponentOperations",
                column: "ComponentId");

            // H-1 Hollow ell: 25 min per piece was the whole manufacturing time, with cutting at 5.
            // Cutting is now 1.5 min, so the piece goes to Cut 1.5 + the other 20 min (to be split
            // into weld, drill detail, deburr and inserts) = 21.5 min. Only if it still has the old 25.
            migrationBuilder.Sql(
                "INSERT INTO ComponentOperations (ComponentId, Step, MinutesPerPiece, SharePercent, SortOrder) " +
                "SELECT Id, 'Cut', '1.5', '100.0', 0 FROM FabricationComponents WHERE Name = 'H-1 Hollow ell' AND CAST(MinutesPerUnit AS REAL) = 25;");
            migrationBuilder.Sql(
                "INSERT INTO ComponentOperations (ComponentId, Step, MinutesPerPiece, SharePercent, SortOrder) " +
                "SELECT Id, 'Other work (split into weld, drill detail, deburr, inserts)', '20.0', '100.0', 1 FROM FabricationComponents WHERE Name = 'H-1 Hollow ell' AND CAST(MinutesPerUnit AS REAL) = 25;");
            migrationBuilder.Sql(
                "UPDATE FabricationComponents SET MinutesPerUnit = '21.5' WHERE Name = 'H-1 Hollow ell' AND CAST(MinutesPerUnit AS REAL) = 25;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComponentOperations");
        }
    }
}
