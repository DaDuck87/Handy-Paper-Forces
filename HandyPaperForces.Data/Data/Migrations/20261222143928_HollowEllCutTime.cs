using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HandyPaperForces.Data.Migrations
{
    /// <inheritdoc />
    public partial class HollowEllCutTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // H-1 Hollow ell cut time: 1.5 minutes per piece (was 25). Only changes the library
            // entry if it still has the old preloaded value, so a time set by hand is left alone.
            migrationBuilder.Sql(
                "UPDATE FabricationComponents SET MinutesPerUnit = '1.5' " +
                "WHERE Name = 'H-1 Hollow ell' AND CAST(MinutesPerUnit AS REAL) = 25;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE FabricationComponents SET MinutesPerUnit = '25.0' " +
                "WHERE Name = 'H-1 Hollow ell' AND CAST(MinutesPerUnit AS REAL) = 1.5;");
        }
    }
}
