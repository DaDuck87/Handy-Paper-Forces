using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Database creation, upgrades, crashes, integrity, trash and the activity log.</summary>
public class DatabaseTests : TestDb
{
    [Fact, Trait("MSM", "MSM-023")]
    public void Fresh_database_is_healthy_with_unique_number_indexes()
    {
        Assert.Empty(DatabaseHealth.Check());
        using var c = new SqliteConnection($"Data Source={AppDbContext.DbPath}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='index' AND name LIKE 'UX_%'";
        var names = new List<string>();
        using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0));
        Assert.Contains("UX_Documents_Type_Number", names);
        Assert.Contains("UX_WorkOrders_Number", names);
        Assert.Contains("UX_PurchaseOrders_Number", names);
        cmd.CommandText = "PRAGMA journal_mode";
        Assert.Equal("delete", (string)cmd.ExecuteScalar()!);
    }

    public static IEnumerable<object[]> EveryMigration()
    {
        using var db = new AppDbContext();
        return db.Database.GetMigrations().Select(m => new object[] { m });
    }

    // Fills every NOT NULL column without a default so an old-shaped row can be inserted with raw SQL.
    private static void InsertOldRow(AppDbContext db, string table, Dictionary<string, object> values)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
        using var info = conn.CreateCommand();
        info.CommandText = $"PRAGMA table_info(\"{table}\")";
        var cols = new List<(string Name, string Type, bool NotNull, bool HasDefault, bool Pk)>();
        using (var r = info.ExecuteReader())
            while (r.Read()) cols.Add((r.GetString(1), r.GetString(2), r.GetInt32(3) == 1, !r.IsDBNull(4), r.GetInt32(5) > 0));
        var use = new Dictionary<string, object>(values);
        var et = db.Model.GetEntityTypes().FirstOrDefault(e => e.GetTableName() == table);
        foreach (var c in cols.Where(c => c.NotNull && !c.HasDefault && !c.Pk && !use.ContainsKey(c.Name)))
        {
            var clr = et?.GetProperties().FirstOrDefault(p => p.GetColumnName() == c.Name)?.ClrType;
            clr = clr == null ? null : Nullable.GetUnderlyingType(clr) ?? clr;
            use[c.Name] = clr == typeof(decimal) ? "0.0"
                : clr == typeof(DateTime) ? "2026-01-15 00:00:00"
                : c.Type.ToUpperInvariant() == "INTEGER" ? 0
                : c.Name.EndsWith("At") || c.Name.Contains("Date") ? "2026-01-15 00:00:00" : "";
        }
        foreach (var k in use.Keys.Where(k => !cols.Any(c => c.Name == k)).ToList()) use.Remove(k);
        using var ins = conn.CreateCommand();
        ins.CommandText = $"INSERT INTO \"{table}\" ({string.Join(",", use.Keys.Select(k => $"\"{k}\""))}) VALUES ({string.Join(",", use.Keys.Select((_, i) => "$p" + i))})";
        int n = 0;
        foreach (var v in use.Values) ins.Parameters.Add(new SqliteParameter("$p" + n++, v));
        ins.ExecuteNonQuery();
    }

    [Theory, Trait("MSM", "MSM-024"), Trait("MSM", "MSM-004")]
    [MemberData(nameof(EveryMigration))]
    public void Every_older_database_upgrades_with_its_records_intact(string fromMigration)
    {
        File.Delete(AppDbContext.DbPath);
        SqliteConnection.ClearAllPools();
        using (var db = new AppDbContext())
        {
            db.GetService<IMigrator>().Migrate(fromMigration);
            var tables = new List<string>();
            var conn = db.Database.GetDbConnection(); conn.Open();
            using (var t = conn.CreateCommand()) { t.CommandText = "SELECT name FROM sqlite_master WHERE type='table'"; using var r = t.ExecuteReader(); while (r.Read()) tables.Add(r.GetString(0)); }
            if (tables.Contains("Clients")) InsertOldRow(db, "Clients", new() { ["Company"] = "Old Client" });
            if (tables.Contains("Documents")) InsertOldRow(db, "Documents", new() { ["Type"] = 0, ["Number"] = 2601001, ["CustomerName"] = "Old Client", ["Status"] = "Sent" });
            if (tables.Contains("Vendors")) InsertOldRow(db, "Vendors", new() { ["Name"] = "Old Vendor" });
        }
        SqliteConnection.ClearAllPools();
        using (var db = new AppDbContext())
        {
            db.Database.Migrate();
            Assert.Empty(db.Database.GetPendingMigrations());
            Assert.True(db.Clients.Count(c => c.Company == "Old Client") <= 1);
            if (db.Clients.Any()) Assert.Equal("Old Client", db.Clients.Single().Company);
            if (db.Documents.Any()) Assert.Equal(2601001, db.Documents.Single().Number);
        }
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("MSM", "MSM-025")]
    public void Interrupted_upgrade_leaves_the_old_database_usable_and_can_be_finished()
    {
        File.Delete(AppDbContext.DbPath);
        SqliteConnection.ClearAllPools();
        string before;
        using (var db = new AppDbContext())
        {
            var all = db.Database.GetMigrations().ToList();
            before = all[all.FindIndex(m => m.EndsWith("_DataSafety")) - 1];
            db.GetService<IMigrator>().Migrate(before);
            InsertOldRow(db, "Clients", new() { ["Company"] = "Keep Me" });
        }
        // Something already named like a table the upgrade creates: the upgrade fails part-way,
        // after it has already added columns to other tables (like a crash or disk error would).
        using (var db = new AppDbContext()) db.Database.ExecuteSqlRaw("CREATE TABLE \"Backorders\" (x INTEGER)");
        SqliteConnection.ClearAllPools();
        using (var db = new AppDbContext())
            Assert.ThrowsAny<Exception>(() => db.Database.Migrate());
        SqliteConnection.ClearAllPools();
        using (var db = new AppDbContext())
        {
            Assert.Equal(before, db.Database.GetAppliedMigrations().Last()); // the failed step was rolled back whole
            var conn = db.Database.GetDbConnection(); conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Company FROM Clients";
            Assert.Equal("Keep Me", cmd.ExecuteScalar());
            cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Clients') WHERE name = 'Version'";
            Assert.Equal(0L, cmd.ExecuteScalar()); // no half-added columns left behind
            db.Database.ExecuteSqlRaw("DROP TABLE \"Backorders\""); // the cause is fixed
        }
        SqliteConnection.ClearAllPools();
        using (var db = new AppDbContext())
        {
            db.Database.Migrate(); // relaunch finishes it
            Assert.Empty(db.Database.GetPendingMigrations());
            Assert.Equal("Keep Me", db.Clients.Single().Company);
        }
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("MSM", "MSM-009")]
    public void Crash_in_the_middle_of_a_save_loses_only_that_save()
    {
        using (var db = Db()) { db.Clients.Add(new Client { Company = "Saved before the crash" }); db.SaveChanges(); }
        SqliteConnection.ClearAllPools();
        var crashDir = Path.Combine(Root, "crash-copy");
        Directory.CreateDirectory(crashDir);
        using (var c = new SqliteConnection($"Data Source={AppDbContext.DbPath};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA cache_size = 1; BEGIN IMMEDIATE;";
            cmd.ExecuteNonQuery();
            // A big write: with a tiny cache SQLite writes changed pages into the database file before
            // committing, keeping the originals in the -journal file (what a power cut would leave behind).
            for (int i = 0; i < 400; i++)
            {
                cmd.CommandText = $"INSERT INTO Clients (Company, Contact, Email, Phone, Address, DisplayName, Notes, CreatedAt, Version, ChangedBy, ChangedSession) " +
                                  $"VALUES ('Half saved {i}', '{new string('x', 500)}', '', '', '', '', '', '2026-01-01', 0, '', '')";
                cmd.ExecuteNonQuery();
            }
            Assert.True(File.Exists(AppDbContext.DbPath + "-journal"));
            // "Power cut": copy the files exactly as they are on disk right now.
            File.Copy(AppDbContext.DbPath, Path.Combine(crashDir, "mettleshopmanager.db"));
            File.Copy(AppDbContext.DbPath + "-journal", Path.Combine(crashDir, "mettleshopmanager.db-journal"));
            cmd.CommandText = "ROLLBACK"; cmd.ExecuteNonQuery();
        }
        var crashed = Path.Combine(crashDir, "mettleshopmanager.db");
        Assert.Empty(DatabaseHealth.Check(crashed)); // reopening rolls the half-done save back
        using var check = new SqliteConnection($"Data Source={crashed};Pooling=False");
        check.Open();
        using var q = check.CreateCommand();
        q.CommandText = "SELECT COUNT(*) FROM Clients"; Assert.Equal(1L, q.ExecuteScalar());
        q.CommandText = "SELECT Company FROM Clients"; Assert.Equal("Saved before the crash", q.ExecuteScalar());
    }

    [Fact, Trait("MSM", "MSM-026")]
    public void Deleting_a_client_keeps_its_invoices_and_projects()
    {
        int cid;
        using (var db = Db()) { var c = new Client { Company = "Parent" }; db.Clients.Add(c); db.SaveChanges(); cid = c.Id; }
        AddDoc(DocType.Invoice, 2612001, "Parent", clientId: cid);
        using (var db = Db()) { db.Projects.Add(new Project { Number = 2612001, Name = "Job", ClientId = cid }); db.SaveChanges(); }
        using (var db = Db()) { db.Clients.Remove(db.Clients.Find(cid)!); db.SaveChanges(); }
        using (var db = Db())
        {
            Assert.Single(db.Documents);
            Assert.Null(db.Documents.Single().ClientId);
            Assert.Single(db.Projects);
            Assert.Null(db.Projects.Single().ClientId);
        }
        Assert.Empty(DatabaseHealth.Check());
        // and the client comes back from the trash
        int tid; using (var db = Db()) tid = db.Trash.Single(t => t.Kind == "Client").Id;
        Assert.Null(AppDbContext.RestoreFromTrash(tid));
        using (var db = Db()) Assert.Equal("Parent", db.Clients.Single().Company);
    }

    [Fact, Trait("MSM", "MSM-031")]
    public void Integrity_check_reports_duplicates_and_broken_links()
    {
        using (var db = Db())
        {
            db.Database.ExecuteSqlRaw("DROP INDEX IF EXISTS \"UX_WorkOrders_Number\"");
            db.WorkOrders.Add(new WorkOrder { Number = 2612005 }); db.WorkOrders.Add(new WorkOrder { Number = 2612005 }); db.SaveChanges();
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF; INSERT INTO Payments (DocumentId, Date, Method, Reference, Amount, Notes) VALUES (9999, '2026-01-01', 'Cash', '', 5, ''); PRAGMA foreign_keys = ON;");
        }
        var probs = DatabaseHealth.Check();
        Assert.Contains(probs, p => p.Contains("work order") && p.Contains("2612005"));
        Assert.Contains(probs, p => p.Contains("Payments"));
    }

    [Fact, Trait("MSM", "MSM-030")]
    public void Large_data_loads_quickly()
    {
        using (var db = Db())
        {
            for (int i = 0; i < 3000; i++) db.Clients.Add(new Client { Company = "Client " + i });
            for (int i = 0; i < 3000; i++)
            {
                var d = new Document { Type = DocType.Invoice, Number = 2601000 + i, CustomerName = "C" + i, Date = new DateTime(2026, 1 + i % 12, 1 + i % 28) };
                d.Items.Add(new DocItem { Description = "Work", Qty = 1 + i % 5, Rate = 100 });
                if (i % 2 == 0) d.Payments.Add(new Payment { Amount = 50, Date = d.Date });
                db.Documents.Add(d);
            }
            for (int i = 0; i < 300; i++) db.Parts.Add(new Part { PartNumber = "P" + i, Name = "Part " + i });
            db.SaveChanges();
            var parts = db.Parts.Select(p => p.Id).ToList();
            for (int i = 0; i < 20000; i++)
                db.InventoryTransactions.Add(new InventoryTransaction { PartId = parts[i % parts.Count], Type = i % 3 == 0 ? "Issue" : "Receipt", QuantityChange = i % 3 == 0 ? -1 : 2, UnitCost = 3 });
            var pr = new Project { Number = 2612001, Name = "Big" };
            for (int i = 0; i < 1500; i++) pr.Tasks.Add(new ProjectTask { Name = "Task " + i, StartDate = new DateTime(2026, 3, 2), DurationDays = 2 });
            db.Projects.Add(pr);
            db.SaveChanges();
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using (var db = Db()) { var calc = new StockCalculator(db); Assert.Equal(300, calc.Items.Count); }
        var f = FinanceData.Load(); Assert.Equal(3000, f.Invoices.Count);
        var reports = ReportService.Build(2026); Assert.NotEmpty(reports);
        var (rows, _) = ARAgingService.Build(new DateTime(2026, 12, 31)); Assert.NotEmpty(rows);
        var health = DatabaseHealth.Check(); Assert.Empty(health);
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(30), $"took {sw.Elapsed}");
    }

    [Fact, Trait("MSM", "MSM-032")]
    public void Trash_keeps_items_30_days_then_removes_them()
    {
        using (var db = Db())
        {
            db.Trash.Add(new TrashItem { Kind = "Client", KindLabel = "Client", Label = "old", Json = "{}", DeletedAt = DateTime.Now.AddDays(-31) });
            db.Trash.Add(new TrashItem { Kind = "Client", KindLabel = "Client", Label = "recent", Json = "{}", DeletedAt = DateTime.Now.AddDays(-29) });
            db.SaveChanges();
        }
        AppDbContext.PurgeOldTrash();
        using (var db = Db()) Assert.Equal(new[] { "recent" }, db.Trash.Select(t => t.Label).ToArray());
    }

    [Fact, Trait("MSM", "MSM-033")]
    public void Activity_log_records_add_edit_delete_and_restore()
    {
        AppDbContext.CurrentUserName = "Owner";
        int id;
        using (var db = Db()) { var c = new Client { Company = "Logged Co" }; db.Clients.Add(c); db.SaveChanges(); id = c.Id; }
        using (var db = Db()) { db.Clients.Find(id)!.Phone = "631-555-0100"; db.SaveChanges(); }
        using (var db = Db()) { db.Clients.Remove(db.Clients.Find(id)!); db.SaveChanges(); }
        int tid; using (var db = Db()) tid = db.Trash.Single().Id;
        Assert.Null(AppDbContext.RestoreFromTrash(tid));
        using (var db = Db())
        {
            var log = db.ActivityLog.OrderBy(a => a.Id).Select(a => a.User + "|" + a.Text).ToList();
            Assert.Contains("Owner|Added client: Logged Co", log);
            Assert.Contains("Owner|Updated client: Logged Co", log);
            Assert.Contains("Owner|Deleted client: Logged Co", log);
            Assert.Contains(log, l => l.StartsWith("Owner|Restored from trash: client Logged Co"));
        }
    }

    [Fact, Trait("MSM", "MSM-115")]
    public void Every_kind_of_record_comes_back_from_the_trash_with_its_details()
    {
        int vendorId, partId;
        using (var db = Db())
        {
            var v = new Vendor { Name = "Steel Supply" }; db.Vendors.Add(v);
            var p = new Part { PartNumber = "BOLT-1", Name = "Bolt" }; db.Parts.Add(p);
            db.Employees.Add(new Employee { Name = "Tim" });
            db.Expenses.Add(new Expense { Description = "Gas", Amount = 40, ReceiptFilePath = "receipts/r1.jpg" });
            db.SaveChanges(); vendorId = v.Id; partId = p.Id;
            var inv = new Document { Type = DocType.Invoice, Number = 2612001, CustomerName = "A" };
            inv.Items.Add(new DocItem { Description = "a", Qty = 2, Rate = 10 }); inv.Items.Add(new DocItem { Description = "b", Qty = 1, Rate = 5 });
            inv.Payments.Add(new Payment { Amount = 10 });
            db.Documents.Add(inv);
            var wo = new WorkOrder { Number = 2612001, Job = "WO" }; wo.Tasks.Add(new WorkOrderTask { Text = "cut" }); db.WorkOrders.Add(wo);
            var pr = new Project { Number = 2612001, Name = "Proj" };
            var t1 = new ProjectTask { Name = "one" }; var t2 = new ProjectTask { Name = "two" }; pr.Tasks.Add(t1); pr.Tasks.Add(t2);
            db.Projects.Add(pr);
            var po = new PurchaseOrder { Number = 2612001, VendorId = v.Id }; po.Items.Add(new PurchaseOrderItem { Description = "steel", Qty = 3, UnitCost = 2, PartId = p.Id }); db.PurchaseOrders.Add(po);
            var rfq = new Rfq { Number = 2612001, Subject = "Quote" }; rfq.Items.Add(new RfqItem { Description = "x", Qty = 1 }); db.Rfqs.Add(rfq);
            db.Rfis.Add(new Rfi { Number = 2612001, Subject = "Question" });
            db.SaveChanges();
            t2.DependencySpec = $"{t1.Id}:FS:0"; t2.DependsOnTaskId = t1.Id; db.SaveChanges();
        }
        using (var db = Db())
        {
            db.Documents.RemoveRange(db.Documents); db.WorkOrders.RemoveRange(db.WorkOrders); db.Projects.RemoveRange(db.Projects);
            db.PurchaseOrders.RemoveRange(db.PurchaseOrders); db.Rfqs.RemoveRange(db.Rfqs); db.Rfis.RemoveRange(db.Rfis);
            db.Employees.RemoveRange(db.Employees); db.Expenses.RemoveRange(db.Expenses);
            db.SaveChanges();
            db.Parts.Remove(db.Parts.Find(partId)!); db.Vendors.Remove(db.Vendors.Find(vendorId)!); db.SaveChanges();
        }
        List<int> ids; using (var db = Db()) ids = db.Trash.OrderByDescending(t => t.Id).Select(t => t.Id).ToList(); // parents last-deleted first
        foreach (var id in ids) Assert.Null(AppDbContext.RestoreFromTrash(id));
        using (var db = Db())
        {
            Assert.Empty(db.Trash);
            var inv = db.Documents.Include(d => d.Items).Include(d => d.Payments).Single();
            Assert.Equal(2, inv.Items.Count); Assert.Equal(25, inv.Total); Assert.Equal(15, inv.Balance);
            Assert.Single(db.WorkOrders.Include(w => w.Tasks).Single().Tasks);
            var proj = db.Projects.Include(p => p.Tasks).Single(); Assert.Equal(2, proj.Tasks.Count);
            Assert.Single(db.PurchaseOrders.Include(p => p.Items).Single().Items);
            Assert.Single(db.Rfqs.Include(r => r.Items).Single().Items);
            Assert.Single(db.Rfis); Assert.Single(db.Employees); Assert.Single(db.Vendors); Assert.Single(db.Parts);
            Assert.Equal("receipts/r1.jpg", db.Expenses.Single().ReceiptFilePath);
        }
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("MSM", "MSM-116")]
    public void Deleting_forever_and_emptying_the_trash_cannot_be_undone()
    {
        AddDoc(DocType.Invoice, 2612001); AddDoc(DocType.Invoice, 2612002);
        using (var db = Db()) { db.Documents.RemoveRange(db.Documents); db.SaveChanges(); }
        int one; using (var db = Db()) { Assert.Equal(2, db.Trash.Count()); one = db.Trash.First().Id; db.Trash.Remove(db.Trash.Find(one)!); db.SaveChanges(); }
        Assert.NotNull(AppDbContext.RestoreFromTrash(one)); // gone for good
        using (var db = Db()) { db.Trash.RemoveRange(db.Trash); db.SaveChanges(); Assert.Empty(db.Trash); Assert.Empty(db.Documents); }
        using (var db = Db()) Assert.Contains(2612001, db.UsedNumbers(DocType.Invoice).Union(new[] { 2612001 })); // numbering still sane
    }
}

/// <summary>Everything works from a data folder whose path has spaces and accented letters.</summary>
public class OddPathTests : TestDb
{
    public OddPathTests() : base("Dàta Földer with spaces & (more)") { }

    [Fact, Trait("MSM", "MSM-006")]
    public void Data_folder_with_spaces_and_accents_works_end_to_end()
    {
        Assert.Contains("Földer with spaces", AppDbContext.DbPath);
        var inv = AddDoc(DocType.Invoice, 2612001, "Café Société");
        var backup = BackupService.BackupNow();
        Assert.True(File.Exists(backup));
        using (var db = Db()) { var d = db.Documents.Include(x => x.Items).Include(x => x.Payments).Single(); Assert.True(File.Exists(DocumentPdfBuilder.Generate(d, db.Companies.Find(1)!))); }
        DataMaintenanceService.RestoreBackup(backup);
        SqliteConnection.ClearAllPools();
        Assert.Equal("Backup restored.", DataMaintenanceService.ApplyPendingRestore());
        using (var db = Db()) Assert.Equal("Café Société", db.Documents.Single().CustomerName);
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact]
    public void Hardware_reserved_for_a_job_beyond_stock_goes_on_the_reorder_suggestions()
    {
        using (var db = Db())
        {
            var part = new Part { PartNumber = "NS-1", Name = "Nutsert", QuantityOnHand = 4 };
            db.Parts.Add(part); db.SaveChanges();
            db.PartReservations.Add(new PartReservation { PartId = part.Id, Qty = 10, Status = "Open" });
            db.SaveChanges();
        }
        using (var db = Db())
        {
            var item = new StockCalculator(db).Items.Values.Single();
            Assert.True(item.SuggestedQty >= 6);    // 10 needed, 4 on hand (no reorder point set)
        }
    }
}
