using System.Windows;
using HandyPaperForces.Data;

namespace HandyPaperForces;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // First run (or upgrade): make sure the SQLite file and schema exist.
        using var db = new AppDbContext();
        db.Database.EnsureCreated();
    }
}
