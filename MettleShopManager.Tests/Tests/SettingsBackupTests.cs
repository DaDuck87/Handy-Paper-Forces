using System.IO.Compression;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Company settings, data folder, backups, restores, CSV import and the update check.</summary>
public class SettingsBackupTests : TestDb
{
    [Fact, Trait("MSM", "MSM-109")]
    public void Company_settings_are_saved_and_used_on_printouts()
    {
        using (var db = Db())
        {
            var c = db.Companies.Find(1)!;
            c.Name = "Test Shop LLC"; c.Address = "1 Main St, Springfield"; c.Phone = "631-555-0100"; c.Email = "office@shop.example";
            c.PaymentInstructions = "Pay by check"; c.TaxSetAsidePct = 25; c.WorkingDays = "0111110"; c.ShopHoursEnabled = true; c.ShopOpen = "07:00"; c.ShopClose = "15:30";
            db.SaveChanges();
        }
        using (var db = Db())
        {
            var c = db.Companies.Find(1)!;
            Assert.Equal("Test Shop LLC", c.Name);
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
            Assert.Contains("Test Shop", text); Assert.Contains("631-555-0100", text);
        }
    }

    [Fact, Trait("MSM", "MSM-110")]
    public void Data_folder_can_be_moved_and_moved_back()
    {
        AddDoc(DocType.Invoice, 2612001, "Before move");
        var original = AppDbContext.DataFolder;
        var other = Path.Combine(Root, "Shared drive", "MSM data");
        Directory.CreateDirectory(other);
        SqliteConnection.ClearAllPools();
        File.Copy(AppDbContext.DbPath, Path.Combine(other, "mettleshopmanager.db"));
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

    [Fact, Trait("MSM", "MSM-112"), Trait("MSM", "MSM-111")]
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
        var db2 = Path.Combine(check, "mettleshopmanager.db");
        Assert.Empty(DatabaseHealth.Check(db2));
        SqliteConnection.ClearAllPools();
        Assert.Contains(DataMaintenanceService.ListBackups(), b => b.Path == zip);
    }

    [Fact, Trait("MSM", "MSM-113")]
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

    [Fact, Trait("MSM", "MSM-114")]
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
        using (var w = new StreamWriter(z.CreateEntry("mettleshopmanager.db").Open())) w.Write(new string('x', 10000));
        DataMaintenanceService.RestoreBackup(corrupt);
        SqliteConnection.ClearAllPools();
        var msg = DataMaintenanceService.ApplyPendingRestore();
        Assert.StartsWith("The backup could not be restored", msg);
        using var db = Db();
        Assert.Equal("Current data", db.Documents.Single().CustomerName);
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("MSM", "MSM-035")]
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

    [Fact, Trait("MSM", "MSM-108")]
    public void CSV_export_opens_in_Excel_with_accents()
    {
        var path = Path.Combine(Root, "export.csv");
        SafeFile.WriteText(path, CsvWriter.Build(new[] { new[] { "Name", "Total" }, new[] { "Café Société", "1,234.50" } }));
        var bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Contains("\"1,234.50\"", File.ReadAllText(path));
    }

    [Fact, Trait("MSM", "MSM-119")]
    public void Update_check_handles_every_kind_of_answer()
    {
        string Rel(string tag, bool pre = false, string digest = "sha256:abcccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc") =>
            $$"""{"tag_name":"{{tag}}","prerelease":{{(pre ? "true" : "false")}},"assets":[{"name":"MettleShopManager-v9.9.9-win-x64.zip","size":10,"digest":"{{digest}}","browser_download_url":"https://github.com/DaDuck87/Mettle-Shop-Manager/releases/download/{{tag}}/MettleShopManager-v9.9.9-win-x64.zip"}]}""";
        Assert.Equal("9.9.9", UpdateService.ParseRelease(Rel("v9.9.9-beta"), "0.24.0")!.Version);
        Assert.Null(UpdateService.ParseRelease(Rel("v0.1.0"), "0.24.0"));          // older
        Assert.Null(UpdateService.ParseRelease(Rel("v0.24.0-beta"), "0.24.0"));    // same
        Assert.Null(UpdateService.ParseRelease(Rel("v9.9.9", pre: true), "0.24.0"));
        Assert.Equal("9.9.9", UpdateService.ParseRelease(Rel("v.099.0"), "0.24.0")!.Version);   // mistyped tag
        Assert.Null(UpdateService.ParseRelease("{}", "0.24.0"));
        Assert.Null(UpdateService.ParseRelease("[]", "0.24.0"));
        Assert.ThrowsAny<Exception>(() => UpdateService.ParseRelease("<html>offline captive portal</html>", "0.24.0"));
        Assert.True(UpdateService.IsTrustedDownloadUrl("https://github.com/DaDuck87/Any-Name/releases/download/v1/x.zip")); // also after the repository is renamed
        foreach (var bad in new[] { "someone/DaDuck87/releases/download/v1/x.zip", "DaDuck87/x/raw/main/x.zip", "DaDuck87/x/releases/download/v1/../../../../../someone/x/releases/download/v1/x.zip", "DaDuck87//releases/download/v1/x.zip" })
            Assert.False(UpdateService.IsTrustedDownloadUrl("https://github.com/" + bad));
        Assert.False(UpdateService.IsTrustedDownloadUrl("https://evil.example/DaDuck87/Mettle-Shop-Manager/releases/download/v1/x.zip"));
        var zip = Path.Combine(Root, "u.zip"); File.WriteAllBytes(zip, new byte[] { 1, 2, 3 });
        var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant();
        Assert.Null(UpdateService.VerifyDownload(zip, new() { Sha256 = sha, Size = 3 }));
        Assert.NotNull(UpdateService.VerifyDownload(zip, new() { Sha256 = sha.Replace(sha[0], sha[0] == 'a' ? 'b' : 'a'), Size = 3 }));
        Assert.NotNull(UpdateService.VerifyDownload(zip, new() { Sha256 = "", Size = 3 }));
    }

    [Fact, Trait("MSM", "MSM-121")]
    public void Update_helper_script_backs_up_installs_waits_and_rolls_back()
    {
        var files = new UpdateService.HelperFiles(@"C:\Program\MSM", @"C:\Temp", @"C:\state\ok.txt", @"C:\state\fail.txt", @"C:\state\log.txt")
            { New = @"C:\Program\MSM\update-new", Old = @"C:\Program\MSM\previous-version" };
        var s = UpdateService.BuildScript(1234, @"C:\Program\MSM", @"C:\Temp\new", "MettleShopManager.exe",
            @"start """" ""C:\Program\MSM\MettleShopManager.exe""", "9.9.9", files);
        int Pos(string x) { var i = s.IndexOf(x, StringComparison.Ordinal); Assert.True(i >= 0, x); return i; }
        // cmd.exe can miss goto labels in a script without Windows line endings.
        Assert.DoesNotContain("\n", s.Replace("\r\n", ""));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s, @"goto (\w+)")) Assert.Contains("\r\n:" + m.Groups[1].Value + "\r\n", s);
        Assert.True(Pos(@"xcopy ""C:\Temp\new\*"" ""C:\Program\MSM\update-new\""") < Pos(":wait"));   // the slow copy is done before the program closes
        Assert.DoesNotContain("xcopy", UpdateService.BuildScript(1234, @"C:\Program\MSM", null, "MettleShopManager.exe", "start", "9.9.9", files)); // already in place
        Assert.True(Pos(":closed") < Pos(@"if not exist """ + files.Go + @""" goto cancelled"));       // closed without a go: nothing is installed
        Assert.True(Pos("goto cancelled\r\nif exist") < Pos("call :swap"));
        Pos(@"if exist ""C:\state\ok.txt"" goto done");
        Pos("if %n% geq 300 goto rollback");
        Pos("call :restore");
        Pos(@"> ""C:\state\fail.txt"" echo 9.9.9");
        Pos("$_.Path -eq 'C:\\Program\\MSM\\MettleShopManager.exe'");     // only stops the copy in this folder
    }

    [Fact]
    public void Update_with_few_changes_is_put_in_place_and_can_be_undone()
    {
        var root = Path.Combine(Path.GetTempPath(), "msm-inplace-" + Guid.NewGuid().ToString("N"));
        string inst = Path.Combine(root, "inst"), fresh = Path.Combine(root, "new"), old = Path.Combine(root, "old"), zipPath = Path.Combine(root, "u.zip");
        Directory.CreateDirectory(inst); Directory.CreateDirectory(old);
        using (var z = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
            foreach (var (n, text) in new[] { ("a.dll", "same"), ("b.dll", "same"), ("c.dll", "same"), ("d.dll", "same"), ("MettleShopManager.dll", "new"), ("extra.dll", "new") })
            {
                using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(text);
                if (n != "extra.dll") File.WriteAllText(Path.Combine(inst, n), n[0] == 'M' ? "old" : text);
            }
        // Only what changed is unpacked; the other files aren't touched, or even linked.
        Assert.True(UpdateService.Unpack(zipPath, fresh, inst, null, default).ChangesOnly);
        var names = Directory.GetFiles(fresh).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "MettleShopManager.dll", "extra.dll" }, names);

        string Own() => File.ReadAllText(Path.Combine(inst, "MettleShopManager.dll"));
        UpdateService.SwapIn(names, inst, fresh, old);
        Assert.Equal("new", Own()); Assert.True(File.Exists(Path.Combine(inst, "extra.dll"))); Assert.Empty(Directory.GetFiles(fresh));
        Assert.True(UpdateService.SwapBack(names, inst, fresh, old));
        Assert.Equal("old", Own()); Assert.False(File.Exists(Path.Combine(inst, "extra.dll"))); Assert.Empty(Directory.GetFiles(old));
        // Half done: one file swapped, one not.
        UpdateService.SwapIn(names.Take(1).ToList(), inst, fresh, old);
        Assert.True(UpdateService.SwapBack(names, inst, fresh, old));
        Assert.Equal("old", Own()); Assert.Equal(2, Directory.GetFiles(fresh).Length);

        // The helper then doesn't swap, but puts the previous files back if the program closes too early.
        var s = UpdateService.BuildScript(1, @"C:\MSM", null, "MettleShopManager.exe", "start", "9.9.9", new UpdateService.HelperFiles(@"C:\MSM", @"C:\Temp", "ok", "undone", "log"), inPlace: true);
        Assert.DoesNotContain("call :swap", s);
        Assert.Contains("call :restore", s[s.IndexOf("\n:cancelled", StringComparison.Ordinal)..s.IndexOf("\n:stuck", StringComparison.Ordinal)]);
        Directory.Delete(root, true);
    }

    [Fact]
    public void Update_unpacks_without_the_wrapper_folder_and_refuses_paths_outside()
    {
        var root = Path.Combine(Path.GetTempPath(), "msm-unpack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string Zip(string file, params string[] names)
        {
            var path = Path.Combine(root, file);
            using var z = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
            foreach (var n in names) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(n);
            return path;
        }
        long last = 0, total = 0;
        UpdateService.Unpack(Zip("a.zip", "publish-win/app.exe", "publish-win/sub/b.dll"), Path.Combine(root, "a"), null, (d, t) => { Assert.True(d >= last); last = d; total = t; }, default);
        Assert.Equal("publish-win/app.exe", File.ReadAllText(Path.Combine(root, "a", "app.exe")));
        Assert.True(File.Exists(Path.Combine(root, "a", "sub", "b.dll")));
        Assert.Equal(total, last);
        UpdateService.Unpack(Zip("b.zip", "app.exe", "sub/b.dll"), Path.Combine(root, "b"), null, null, default);
        Assert.True(File.Exists(Path.Combine(root, "b", "app.exe")) && File.Exists(Path.Combine(root, "b", "sub", "b.dll")));
        Assert.Throws<InvalidDataException>(() => UpdateService.Unpack(Zip("c.zip", "app.exe", "../evil.txt"), Path.Combine(root, "c"), null, null, default));

        static string Sha(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
        // Only the changed files are downloaded: then each one must match the release's list.
        var list = UpdateService.ParseFileList($"{new string('a', 64)}  u.zip\n{Sha("app.exe")}  app.exe\r\n{Sha("sub/b.dll")}  sub/b.dll\n", new string('a', 64));
        void UnpackChecked(string name) { using var z = System.IO.Compression.ZipFile.OpenRead(Path.Combine(root, "b.zip")); UpdateService.Unpack(z, Path.Combine(root, name), null, null, default, list); }
        UnpackChecked("d");
        Assert.True(File.Exists(Path.Combine(root, "d", "sub", "b.dll")));
        list["sub/b.dll"] = new string('0', 64);
        Assert.Throws<InvalidDataException>(() => UnpackChecked("e"));
        list.Remove("sub/b.dll");
        Assert.Throws<InvalidDataException>(() => UnpackChecked("f"));
        Assert.Throws<InvalidDataException>(() => UpdateService.ParseFileList($"{new string('b', 64)}  u.zip\n{new string('c', 64)}  app.exe\n", new string('a', 64)));
        Assert.False(File.Exists(Path.Combine(root, "evil.txt")));
        // The program's own files count as unchanged only when their contents match, whatever their size and date say.
        var own = Path.Combine(root, "MettleShopManager.dll"); File.WriteAllText(own, "version 1");
        using (var z = System.IO.Compression.ZipFile.Open(Path.Combine(root, "d.zip"), System.IO.Compression.ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(z.CreateEntry("MettleShopManager.dll").Open())) w.Write("version 2");
            using (var w = new StreamWriter(z.CreateEntry("same.dll").Open())) w.Write("version 1");
        }
        using (var z = System.IO.Compression.ZipFile.OpenRead(Path.Combine(root, "d.zip")))
        {
            File.SetLastWriteTime(own, z.Entries[0].LastWriteTime.LocalDateTime);
            Assert.False(UpdateService.IsSameFile(new FileInfo(own), z.Entries[0]));
            Assert.True(UpdateService.IsSameFile(new FileInfo(own), z.Entries[1]));
            Assert.False(UpdateService.IsSameFile(new FileInfo(Path.Combine(root, "missing.dll")), z.Entries[1]));
        }
        Assert.Equal(0xCBF43926u, UpdateService.Crc32(new MemoryStream("123456789"u8.ToArray()))); // the published check value
        Directory.Delete(root, true);
    }

    [Fact]
    public void Release_notes_are_shown_without_markdown()
    {
        var plain = UpdateService.PlainNotes("## Fixed\r\n- **Bold.** Uses `code`\n* second");
        Assert.Equal("Fixed" + Environment.NewLine + "\u2022 Bold. Uses code" + Environment.NewLine + "\u2022 second", plain);
    }
}
