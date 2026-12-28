using System.IO.Compression;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HandyPaperForces.Tests;

/// <summary>Company settings, data folder, backups, restores, CSV import and the update check.</summary>
public class SettingsBackupTests : TestDb
{
    [Fact, Trait("HPF", "HPF-109")]
    public void Company_settings_are_saved_and_used_on_printouts()
    {
        using (var db = Db())
        {
            var c = db.Companies.Find(1)!;
            c.Name = "Handy Force LLC"; c.Address = "1 Main St, Springfield"; c.Phone = "631-555-0100"; c.Email = "office@handyforce.example";
            c.PaymentInstructions = "Pay by check"; c.TaxSetAsidePct = 25; c.WorkingDays = "0111110"; c.ShopHoursEnabled = true; c.ShopOpen = "07:00"; c.ShopClose = "15:30";
            db.SaveChanges();
        }
        using (var db = Db())
        {
            var c = db.Companies.Find(1)!;
            Assert.Equal("Handy Force LLC", c.Name);
            ShopCalendar.Load(c);
            Assert.Equal(new TimeSpan(7, 0, 0), ShopCalendar.Open);
            Assert.Equal(8.5m, ShopCalendar.HoursPerDay);
            Assert.Contains(db.ActivityLog, a => a.Text == "Updated company information");
        }
        var inv = AddDoc(DocType.Invoice, 2612001);
        using (var db = Db())
        {
            var d = db.Documents.Include(x => x.Items).Include(x => x.Payments).Single();
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(DocumentPdfBuilder.Generate(d, db.Companies.Find(1)!));
            var text = string.Join(" ", pdf.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));
            Assert.Contains("Handy", text); Assert.Contains("631-555-0100", text);
        }
    }

    [Fact, Trait("HPF", "HPF-110")]
    public void Data_folder_can_be_moved_and_moved_back()
    {
        AddDoc(DocType.Invoice, 2612001, "Before move");
        var original = AppDbContext.DataFolder;
        var other = Path.Combine(Root, "Shared drive", "HPF data");
        Directory.CreateDirectory(other);
        SqliteConnection.ClearAllPools();
        File.Copy(AppDbContext.DbPath, Path.Combine(other, "handypaperforces.db"));
        AppConfig.SetCustomDataRoot(other);
        Assert.Equal(other, AppDbContext.DataFolder);
        using (var db = Db()) Assert.Equal("Before move", db.Documents.Single().CustomerName);
        AddDoc(DocType.Invoice, 2612002, "In new folder");
        AppConfig.ClearCustomDataRoot();
        SqliteConnection.ClearAllPools();
        Assert.Equal(original, AppDbContext.DataFolder);
        using (var db = Db()) Assert.Single(db.Documents);   // the original folder still has its own copy
        Directory.Delete(other, true);
        AppConfig.SetCustomDataRoot(other);                   // a folder that no longer exists is ignored
        Assert.Equal(original, AppDbContext.DataFolder);
    }

    [Fact, Trait("HPF", "HPF-112"), Trait("HPF", "HPF-111")]
    public void Backup_taken_while_someone_is_saving_is_complete_and_readable()
    {
        File.WriteAllText(Path.Combine(AppDbContext.FilesFolder, "receipt.txt"), "receipt");
        using var stop = new CancellationTokenSource();
        int saves = 0;
        var writer = Task.Run(() =>
        {
            int i = 0;
            while (!stop.IsCancellationRequested)
            {
                using var db = new AppDbContext();
                db.Clients.Add(new Client { Company = "Busy " + i++ }); db.SaveChanges();
                Interlocked.Increment(ref saves);
            }
            return i;
        });
        // Back up only once the other "user" is really saving (on a busy machine the first save can be slow).
        var until = DateTime.Now.AddSeconds(20);
        while (Volatile.Read(ref saves) == 0 && DateTime.Now < until) Thread.Sleep(20);
        Thread.Sleep(100);
        var zip = BackupService.BackupNow("test");
        stop.Cancel();
        var written = writer.Result;
        Assert.True(written > 0);
        Assert.EndsWith("-test.zip", zip);
        Assert.NotNull(BackupService.GetLastBackupDate());
        var check = Path.Combine(Root, "check");
        ZipFile.ExtractToDirectory(zip, check);
        Assert.True(File.Exists(Path.Combine(check, "files", "receipt.txt")));
        var db2 = Path.Combine(check, "handypaperforces.db");
        Assert.Empty(DatabaseHealth.Check(db2));
        SqliteConnection.ClearAllPools();
        Assert.Contains(DataMaintenanceService.ListBackups(), b => b.Path == zip);
    }

    [Fact, Trait("HPF", "HPF-113")]
    public void Restore_brings_back_the_records_and_files_and_keeps_todays_logins()
    {
        AddDoc(DocType.Invoice, 2612001, "In the backup");
        File.WriteAllText(Path.Combine(AppDbContext.FilesFolder, "old.txt"), "old");
        var zip = BackupService.BackupNow();
        AddDoc(DocType.Invoice, 2612002, "Added after the backup");
        AddUser("NewUser");                                      // created after the backup
        File.Delete(Path.Combine(AppDbContext.FilesFolder, "old.txt"));
        DataMaintenanceService.RestoreBackup(zip);               // also takes a safety backup first
        SqliteConnection.ClearAllPools();
        Assert.Equal("Backup restored.", DataMaintenanceService.ApplyPendingRestore());
        using var db = Db();
        Assert.Equal(new[] { "In the backup" }, db.Documents.Select(d => d.CustomerName).ToArray());
        Assert.Single(db.Users, u => u.Username == "NewUser");   // nobody gets locked out by an older backup
        Assert.True(File.Exists(Path.Combine(AppDbContext.FilesFolder, "old.txt")));
        Assert.True(DataMaintenanceService.ListBackups().Count >= 2);
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("HPF", "HPF-114")]
    public void A_bad_backup_never_replaces_the_current_data()
    {
        AddDoc(DocType.Invoice, 2612001, "Current data");
        var notAZip = Path.Combine(Root, "notes.zip"); File.WriteAllText(notAZip, "this is not a zip");
        Assert.ThrowsAny<Exception>(() => DataMaintenanceService.RestoreBackup(notAZip));
        var noDb = Path.Combine(Root, "nodb.zip");
        using (var z = ZipFile.Open(noDb, ZipArchiveMode.Create)) z.CreateEntry("readme.txt");
        Assert.Throws<InvalidOperationException>(() => DataMaintenanceService.RestoreBackup(noDb));
        // a zip that looks right but holds a damaged database: staged, then refused at the swap
        var corrupt = Path.Combine(Root, "corrupt.zip");
        using (var z = ZipFile.Open(corrupt, ZipArchiveMode.Create))
        using (var w = new StreamWriter(z.CreateEntry("handypaperforces.db").Open())) w.Write(new string('x', 10000));
        DataMaintenanceService.RestoreBackup(corrupt);
        SqliteConnection.ClearAllPools();
        var msg = DataMaintenanceService.ApplyPendingRestore();
        Assert.StartsWith("The backup could not be restored", msg);
        using var db = Db();
        Assert.Equal("Current data", db.Documents.Single().CustomerName);
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("HPF", "HPF-035")]
    public void CSV_import_reads_quotes_commas_line_breaks_and_odd_headers()
    {
        var csv = "\uFEFFCompany Name,E-mail,Phone #,Notes\r\n" +
                  "\"Smith, Jones & Co\",ann@sj.example,631-555-0100,\"Line one\nline two\"\r\n" +
                  "Café Société,,,\"She said \"\"hi\"\"\"\r\n" +
                  ",,,\r\n" +                       // blank row skipped
                  "Short Row\r\n" +                  // fewer columns than the header
                  "Smith, Jones & Co,dup@x.example,1,2,3,4\r\n";   // unquoted commas: extra columns ignored
        var path = Path.Combine(Root, "clients.csv");
        File.WriteAllText(path, csv);
        var fields = new Dictionary<string, string[]> { ["company"] = new[] { "Company", "Company Name" }, ["email"] = new[] { "Email", "E-mail" }, ["phone"] = new[] { "Phone", "Phone #" }, ["notes"] = new[] { "Notes" } };
        var recs = CsvService.Records(path, fields);
        Assert.Equal(4, recs.Count);
        Assert.Equal("Smith, Jones & Co", recs[0]["company"]);
        Assert.Equal("Line one\nline two", recs[0]["notes"]);
        Assert.Equal("Café Société", recs[1]["company"]);
        Assert.Equal("She said \"hi\"", recs[1]["notes"]);
        Assert.Equal("Short Row", recs[2]["company"]);
        Assert.Equal("Smith", recs[3]["company"]);
        // and what we write out reads back the same
        var back = CsvService.Parse(CsvWriter.Build(new[] { new[] { "a,b", "say \"x\"", "line\nbreak" } }));
        Assert.Equal(new[] { "a,b", "say \"x\"", "line\nbreak" }, back.Single().ToArray());
    }

    [Fact, Trait("HPF", "HPF-108")]
    public void CSV_export_opens_in_Excel_with_accents()
    {
        var path = Path.Combine(Root, "export.csv");
        SafeFile.WriteText(path, CsvWriter.Build(new[] { new[] { "Name", "Total" }, new[] { "Café Société", "1,234.50" } }));
        var bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Contains("\"1,234.50\"", File.ReadAllText(path));
    }

    [Fact, Trait("HPF", "HPF-119")]
    public void Update_check_handles_every_kind_of_answer()
    {
        string Rel(string tag, bool pre = false, string digest = "sha256:abcccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc") =>
            $$"""{"tag_name":"{{tag}}","prerelease":{{(pre ? "true" : "false")}},"assets":[{"name":"HandyPaperForces-v9.9.9-win-x64.zip","size":10,"digest":"{{digest}}","browser_download_url":"https://github.com/DaDuck87/Handy-Paper-Forces/releases/download/{{tag}}/HandyPaperForces-v9.9.9-win-x64.zip"}]}""";
        Assert.Equal("9.9.9", UpdateService.ParseRelease(Rel("v9.9.9-beta"), "0.24.0")!.Version);
        Assert.Null(UpdateService.ParseRelease(Rel("v0.1.0"), "0.24.0"));          // older
        Assert.Null(UpdateService.ParseRelease(Rel("v0.24.0-beta"), "0.24.0"));    // same
        Assert.Null(UpdateService.ParseRelease(Rel("v9.9.9", pre: true), "0.24.0"));
        Assert.Equal("9.9.9", UpdateService.ParseRelease(Rel("v.099.0"), "0.24.0")!.Version);   // mistyped tag
        Assert.Null(UpdateService.ParseRelease("{}", "0.24.0"));
        Assert.Null(UpdateService.ParseRelease("[]", "0.24.0"));
        Assert.ThrowsAny<Exception>(() => UpdateService.ParseRelease("<html>offline captive portal</html>", "0.24.0"));
        Assert.False(UpdateService.IsTrustedDownloadUrl("https://evil.example/DaDuck87/Handy-Paper-Forces/releases/download/v1/x.zip"));
        var zip = Path.Combine(Root, "u.zip"); File.WriteAllBytes(zip, new byte[] { 1, 2, 3 });
        var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant();
        Assert.Null(UpdateService.VerifyDownload(zip, new() { Sha256 = sha, Size = 3 }));
        Assert.NotNull(UpdateService.VerifyDownload(zip, new() { Sha256 = sha.Replace(sha[0], sha[0] == 'a' ? 'b' : 'a'), Size = 3 }));
        Assert.NotNull(UpdateService.VerifyDownload(zip, new() { Sha256 = "", Size = 3 }));
    }

    [Fact, Trait("HPF", "HPF-121")]
    public void Update_helper_script_backs_up_installs_waits_and_rolls_back()
    {
        var s = UpdateService.BuildScript(1234, @"C:\prev", @"C:\Program\HPF", @"C:\Temp\new", @"C:\state\ok.txt", @"C:\state\fail.txt",
            "HandyPaperForces.exe", @"C:\Program\HPF\HandyPaperForces.exe", @"start """" ""C:\Program\HPF\HandyPaperForces.exe""", "9.9.9",
            @"C:\Program\HPF\HandyPaperForces.exe", @"C:\state\log.txt", @"C:\Temp\status.txt", @"C:\Temp\finished.txt");
        // cmd.exe can miss goto labels in a script without Windows line endings.
        Assert.DoesNotContain("\n", s.Replace("\r\n", ""));
        Assert.DoesNotContain("\n", UpdateService.BuildProgressScript("9.9.9", @"C:\Temp\status.txt", @"C:\Temp\finished.txt").Replace("\r\n", ""));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s, @"goto (\w+)")) Assert.Contains("\r\n:" + m.Groups[1].Value + "\r\n", s);
        int Pos(string x) { var i = s.IndexOf(x, StringComparison.Ordinal); Assert.True(i >= 0, x); return i; }
        Assert.True(Pos(":closed") < Pos(@"xcopy ""C:\Temp\new\*"" ""C:\Program\HPF\"""));
        Pos(@"if exist ""C:\state\ok.txt"" goto done");
        Pos("if %n% geq 300 goto rollback");
        Pos(@"xcopy ""C:\prev\*"" ""C:\Program\HPF\""");
        Pos(@"> ""C:\state\fail.txt"" echo 9.9.9");
        Pos("$_.Path -eq 'C:\\Program\\HPF\\HandyPaperForces.exe'");     // only stops the copy in this folder
    }

    [Fact]
    public void Update_keeps_a_full_copy_of_the_current_version()
    {
        var root = Path.Combine(Path.GetTempPath(), "hpf-aside-" + Guid.NewGuid().ToString("N"));
        var install = Path.Combine(root, "app"); var prev = Path.Combine(root, "prev");
        Directory.CreateDirectory(Path.Combine(install, "sub")); Directory.CreateDirectory(prev);
        File.WriteAllText(Path.Combine(install, "a.exe"), "current"); File.WriteAllText(Path.Combine(install, "sub", "b.dll"), "b");
        File.WriteAllText(Path.Combine(prev, "older.txt"), "older");
        UpdateService.CopyAside(install, prev);
        Assert.Equal("current", File.ReadAllText(Path.Combine(prev, "a.exe")));
        Assert.Equal("b", File.ReadAllText(Path.Combine(prev, "sub", "b.dll")));
        Assert.False(File.Exists(Path.Combine(prev, "older.txt")));
        Assert.True(File.Exists(Path.Combine(install, "a.exe")));
        Directory.Delete(root, true);
    }
}
