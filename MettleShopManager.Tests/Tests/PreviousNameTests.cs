using System.IO.Compression;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Data kept under the program's previous name carries over complete, or stays usable where it is.</summary>
public class PreviousNameTests : TestDb
{
    private readonly List<string> _log = new();
    private string AppData => Path.Combine(Root, "AppData");
    private string Old => Path.Combine(AppData, PreviousName.Id);
    private string Now => Path.Combine(AppData, PreviousName.NewId);

    /// <summary>A user's folder as the previous version left it.</summary>
    private void MakeOldHome()
    {
        using (var db = Db()) { db.Clients.Add(new Client { Company = "Acme" }); db.SaveChanges(); }
        SqliteConnection.ClearAllPools();
        Directory.CreateDirectory(Path.Combine(Old, "files", "Clients", "Acme"));
        File.WriteAllText(Path.Combine(Old, "files", "Clients", "Acme", "drawing.pdf"), "pdf");
        File.WriteAllText(Path.Combine(Old, "theme.txt"), "Dark");
        File.Copy(AppDbContext.DbPath, Path.Combine(Old, PreviousName.Database));
    }

    private static long Clients(string dbFile)
    {
        using var c = new SqliteConnection($"Data Source={dbFile};Mode=ReadOnly;Pooling=False"); c.Open();
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM Clients WHERE Company='Acme'";
        return (long)cmd.ExecuteScalar()!;
    }

    [Fact]
    public void Folder_And_Database_Carry_Over()
    {
        MakeOldHome();
        Assert.Equal(Old, PreviousName.HomeFolder(AppData)); // used where it is until it has been renamed
        Assert.Equal(Path.Combine(Old, PreviousName.Database), PreviousName.DatabaseIn(Old));
        Directory.CreateDirectory(Now); // empty and in the way
        Assert.True(PreviousName.Pending(AppData, Old)); // so a backup is made first

        Assert.True(PreviousName.MoveHome(AppData, _log.Add));
        Assert.True(PreviousName.RenameDatabase(Now, _log.Add));

        Assert.False(PreviousName.Pending(AppData, Now));
        Assert.False(Directory.Exists(Old));
        Assert.Equal(Now, PreviousName.HomeFolder(AppData));
        Assert.Equal(1, Clients(Path.Combine(Now, AppDbContext.DatabaseName)));
        Assert.Equal("pdf", File.ReadAllText(Path.Combine(Now, "files", "Clients", "Acme", "drawing.pdf")));
        Assert.Equal("Dark", File.ReadAllText(Path.Combine(Now, "theme.txt")));
        var before = _log.Count;
        Assert.True(PreviousName.MoveHome(AppData, _log.Add) && PreviousName.RenameDatabase(Now, _log.Add)); // nothing left to do
        Assert.Equal(before, _log.Count);
    }

    [Fact]
    public void New_User_Gets_The_New_Folder() => Assert.Equal(Now, PreviousName.HomeFolder(AppData));

    [Fact]
    public void Two_Folders_With_Data_Are_Both_Kept()
    {
        MakeOldHome();
        Directory.CreateDirectory(Now); File.WriteAllText(Path.Combine(Now, AppDbContext.DatabaseName), "newer");
        Assert.False(PreviousName.MoveHome(AppData, _log.Add));
        Assert.Equal(Now, PreviousName.HomeFolder(AppData));
        Assert.Equal(1, Clients(Path.Combine(Old, PreviousName.Database)));
        Assert.Equal("newer", File.ReadAllText(Path.Combine(Now, AppDbContext.DatabaseName)));
    }

    [Fact]
    public void Data_Stays_In_Use_Where_It_Is_When_It_Cannot_Be_Renamed()
    {
        MakeOldHome();
        File.WriteAllText(Now, "in the way");
        Assert.False(PreviousName.MoveHome(AppData, _log.Add));
        Assert.Equal(Old, PreviousName.HomeFolder(AppData));
        Assert.Equal(1, Clients(PreviousName.DatabaseIn(Old)));
        Assert.Contains("for now", Assert.Single(_log));
        File.Delete(Now);
        Assert.True(PreviousName.MoveHome(AppData, _log.Add)); // the next start
    }

    [Fact]
    public void Other_Files_In_The_New_Folder_Are_Set_Aside()
    {
        MakeOldHome();
        Directory.CreateDirectory(Now); File.WriteAllText(Path.Combine(Now, "note.txt"), "keep");
        Assert.True(PreviousName.MoveHome(AppData, _log.Add));
        Assert.Equal(1, Clients(Path.Combine(Now, PreviousName.Database)));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Directory.GetDirectories(AppData, PreviousName.NewId + "-*").Single(), "note.txt")));
    }

    [Fact]
    public void Settings_Follow_The_Renamed_Folder()
    {
        MakeOldHome();
        Directory.CreateDirectory(Path.Combine(Old, "backups"));
        var elsewhere = Path.Combine(Root, "Shared"); Directory.CreateDirectory(elsewhere);
        File.WriteAllText(Path.Combine(Old, "backupfolder.txt"), Path.Combine(Old, "backups"));
        File.WriteAllText(Path.Combine(Old, "datalocation.txt"), elsewhere);
        Assert.True(PreviousName.MoveHome(AppData, _log.Add));
        Assert.Equal(Path.Combine(Now, "backups"), File.ReadAllText(Path.Combine(Now, "backupfolder.txt")));
        Assert.Equal(elsewhere, File.ReadAllText(Path.Combine(Now, "datalocation.txt")));
    }

    [Fact]
    public void Changes_Still_In_A_Side_File_Are_Kept()
    {
        MakeOldHome();
        var db = Path.Combine(Old, PreviousName.Database);
        using (var c = new SqliteConnection($"Data Source={db};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0; UPDATE Clients SET Company='Changed';";
            cmd.ExecuteNonQuery();
            // As a power cut leaves it: the change is only in the -wal file.
            Directory.CreateDirectory(Now);
            File.Copy(db, Path.Combine(Now, PreviousName.Database)); File.Copy(db + "-wal", Path.Combine(Now, PreviousName.Database + "-wal"));
        }
        Assert.Equal(1, Clients(CopyWithoutSideFile()));
        Assert.True(PreviousName.RenameDatabase(Now, _log.Add));
        Assert.Equal(0, Clients(Path.Combine(Now, AppDbContext.DatabaseName)));
        Assert.Single(Directory.GetFiles(Now));

        string CopyWithoutSideFile() { var f = Path.Combine(Root, "alone.db"); File.Copy(Path.Combine(Now, PreviousName.Database), f); return f; }
    }

    [Fact]
    public void An_Interrupted_Save_Is_Undone_Before_The_Rename()
    {
        MakeOldHome();
        var db = Path.Combine(Old, PreviousName.Database);
        Directory.CreateDirectory(Now);
        using (var c = new SqliteConnection($"Data Source={db};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=DELETE; PRAGMA cache_size=1; PRAGMA cache_spill=1; BEGIN IMMEDIATE; UPDATE Clients SET Company='Half';" +
                "CREATE TABLE Filler(x); WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<2000) INSERT INTO Filler SELECT randomblob(900) FROM n;";
            cmd.ExecuteNonQuery();
            File.Copy(db, Path.Combine(Now, PreviousName.Database)); File.Copy(db + "-journal", Path.Combine(Now, PreviousName.Database + "-journal"));
        }
        Assert.True(PreviousName.RenameDatabase(Now, _log.Add));
        Assert.Equal(1, Clients(Path.Combine(Now, AppDbContext.DatabaseName)));
    }

    [Fact]
    public void Backups_From_Before_The_Name_Change_Can_Be_Restored()
    {
        using (var db = Db()) { db.Clients.Add(new Client { Company = "Acme" }); db.SaveChanges(); }
        SqliteConnection.ClearAllPools();
        var zip = Path.Combine(Root, "old-backup.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            z.CreateEntryFromFile(AppDbContext.DbPath, PreviousName.Database);
            using var w = new StreamWriter(z.CreateEntry("files/Clients/Acme/other.db").Open()); w.Write("an attachment");
        }
        using (var db = Db()) { db.Clients.RemoveRange(db.Clients); db.SaveChanges(); }
        DataMaintenanceService.StageRestore(zip);
        Assert.Equal("Backup restored.", DataMaintenanceService.ApplyPendingRestore());
        using (var db = Db()) Assert.Equal("Acme", db.Clients.Single().Company);
        Assert.True(File.Exists(Path.Combine(AppDbContext.FilesFolder, "Clients", "Acme", "other.db")));
        Assert.Null(DataMaintenanceService.DatabaseEntry(new[] { "a.db", "b.db" }));
        Assert.Null(DataMaintenanceService.DatabaseEntry(new[] { "readme.txt", "files/x.db" }));
    }
}
