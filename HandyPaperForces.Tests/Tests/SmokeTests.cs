using HandyPaperForces.Data;
using Xunit;
namespace HandyPaperForces.Tests;
public class SmokeTests : TestDb
{
    [Fact, Trait("HPF", "HPF-023")]
    public void Fresh_database_is_created_healthy()
    {
        Assert.Empty(DatabaseHealth.Check());
        Assert.StartsWith(Root, AppDbContext.DbPath);
    }
}
