using MettleShopManager.Data;
using Xunit;
namespace MettleShopManager.Tests;
public class SmokeTests : TestDb
{
    [Fact, Trait("MSM", "MSM-023")]
    public void Fresh_database_is_created_healthy()
    {
        Assert.Empty(DatabaseHealth.Check());
        Assert.StartsWith(Root, AppDbContext.DbPath);
    }
}
