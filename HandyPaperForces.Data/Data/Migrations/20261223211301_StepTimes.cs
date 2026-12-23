using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HandyPaperForces.Data.Migrations
{
    /// <inheritdoc />
    public partial class StepTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Measured step times for two preloaded parts. Only changed if the steps are still the ones the
            // program put there (a part the user has re-split is left alone).
            // Hollow ell: details 3.5 min per side (1 in 4 pieces one side, 1 in 4 both sides); the rest
            // of "other work" shrinks by the same amount, so the part's total stays 21.5 min.
            migrationBuilder.Sql(@"
DELETE FROM ComponentOperations WHERE ComponentId IN (
    SELECT c.Id FROM FabricationComponents c WHERE c.Name = 'H-1 Hollow ell'
      AND (SELECT COUNT(*) FROM ComponentOperations o WHERE o.ComponentId = c.Id) = 2
      AND EXISTS (SELECT 1 FROM ComponentOperations o WHERE o.ComponentId = c.Id AND o.Step = 'Cut' AND CAST(o.MinutesPerPiece AS REAL) = 1.5)
      AND EXISTS (SELECT 1 FROM ComponentOperations o WHERE o.ComponentId = c.Id AND o.Step LIKE 'Other work%' AND CAST(o.MinutesPerPiece AS REAL) = 20));
INSERT INTO ComponentOperations (ComponentId, Step, MinutesPerPiece, SharePercent, SortOrder)
SELECT c.Id, x.Step, x.Mins, x.Share, x.Ord FROM FabricationComponents c,
    (SELECT 'Cut' AS Step, '1.5' AS Mins, '100.0' AS Share, 0 AS Ord
     UNION ALL SELECT 'Detail, one side', '3.5', '25.0', 1
     UNION ALL SELECT 'Detail, both sides', '7.0', '25.0', 2
     UNION ALL SELECT 'Other work (split into weld, deburr, inserts)', '17.375', '100.0', 3) x
WHERE c.Name = 'H-1 Hollow ell' AND NOT EXISTS (SELECT 1 FROM ComponentOperations o WHERE o.ComponentId = c.Id);

-- Clamp bar: cut 18 seconds a piece (to be checked); the rest stays other work, total 6 min.
INSERT INTO ComponentOperations (ComponentId, Step, MinutesPerPiece, SharePercent, SortOrder)
SELECT c.Id, x.Step, x.Mins, '100.0', x.Ord FROM FabricationComponents c,
    (SELECT 'Cut' AS Step, '0.3' AS Mins, 0 AS Ord
     UNION ALL SELECT 'Other work (split into weld, drill detail, deburr, inserts)', '5.7', 1) x
WHERE c.Name = 'H-2 Clamp bar' AND CAST(c.MinutesPerUnit AS REAL) = 6
  AND NOT EXISTS (SELECT 1 FROM ComponentOperations o WHERE o.ComponentId = c.Id);");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
