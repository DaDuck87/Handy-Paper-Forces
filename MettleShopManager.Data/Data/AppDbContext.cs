using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MettleShopManager.Data;

public class AppDbContext : DbContext
{
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocItem> DocItems => Set<DocItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<ProjectSheetLine> ProjectSheetLines => Set<ProjectSheetLine>();
    public DbSet<PartDocument> PartDocuments => Set<PartDocument>();
    public DbSet<ProjectAttachment> ProjectAttachments => Set<ProjectAttachment>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<HousePart> HouseParts => Set<HousePart>();
    public DbSet<BomItem> BomItems => Set<BomItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<FabricationComponent> FabricationComponents => Set<FabricationComponent>();
    public DbSet<ComponentOperation> ComponentOperations => Set<ComponentOperation>();
    public DbSet<AssemblyChild> AssemblyChildren => Set<AssemblyChild>();
    public DbSet<AssemblyHardware> AssemblyHardware => Set<AssemblyHardware>();
    public DbSet<ProjectHardware> ProjectHardware => Set<ProjectHardware>();
    public DbSet<SystemTypeAssembly> SystemTypeAssemblies => Set<SystemTypeAssembly>();
    public DbSet<RememberedSignIn> RememberedSignIns => Set<RememberedSignIn>();
    public DbSet<AppRole> AppRoles => Set<AppRole>();
    public DbSet<ShopDayException> ShopDayExceptions => Set<ShopDayException>();
    public DbSet<TimeEstimate> TimeEstimates => Set<TimeEstimate>();
    public DbSet<TimeEstimateItem> TimeEstimateItems => Set<TimeEstimateItem>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<TimeClockEntry> TimeClockEntries => Set<TimeClockEntry>();
    public DbSet<TimeChange> TimeChanges => Set<TimeChange>();
    public DbSet<MileageEntry> MileageEntries => Set<MileageEntry>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollRunItem> PayrollRunItems => Set<PayrollRunItem>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PriceListItem> PriceListItems => Set<PriceListItem>();
    public DbSet<ActivityLogEntry> ActivityLog => Set<ActivityLogEntry>();
    public DbSet<TrashItem> Trash => Set<TrashItem>();
    public DbSet<Rfq> Rfqs => Set<Rfq>();
    public DbSet<RfqItem> RfqItems => Set<RfqItem>();
    public DbSet<RfqVendor> RfqVendors => Set<RfqVendor>();
    public DbSet<Rfi> Rfis => Set<Rfi>();
    public DbSet<ChangeOrder> ChangeOrders => Set<ChangeOrder>();
    public DbSet<ProjectBillingLine> ProjectBillingLines => Set<ProjectBillingLine>();
    public DbSet<PartReservation> PartReservations => Set<PartReservation>();
    public DbSet<Backorder> Backorders => Set<Backorder>();
    public DbSet<Assembly> Assemblies => Set<Assembly>();
    public DbSet<SystemType> SystemTypes => Set<SystemType>();
    public DbSet<WorkOrderTask> WorkOrderTasks => Set<WorkOrderTask>();
    public DbSet<WorkOrderPhoto> WorkOrderPhotos => Set<WorkOrderPhoto>();
    public DbSet<AssemblyComponent> AssemblyComponents => Set<AssemblyComponent>();
    public DbSet<AssemblyTask> AssemblyTasks => Set<AssemblyTask>();
    public DbSet<ProjectAssembly> ProjectAssemblies => Set<ProjectAssembly>();
    public DbSet<ProjectComponent> ProjectComponents => Set<ProjectComponent>();
    public DbSet<BomRevision> BomRevisions => Set<BomRevision>();
    public DbSet<TaskTemplate> TaskTemplates => Set<TaskTemplate>();

    /// <summary>Username written into the activity log / trash. Set by the app at sign-in.</summary>
    public static string CurrentUserName { get; set; } = "";

    /// <summary>When true, deletes are not copied to the trash and nothing is logged
    /// (used by "Delete database" and by restoring from the trash).</summary>
    public bool SuppressTracking { get; set; }

    public static string DefaultDataFolder => AppConfig.ConfigDir;

    public static string DataFolder
    {
        get
        {
            var folder = AppConfig.GetCustomDataRoot() ?? DefaultDataFolder;
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string FilesFolder
    {
        get
        {
            var folder = Path.Combine(DataFolder, "files");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    /// <summary>Kinds of project document, each with its own folder inside the project's folder.</summary>
    public static readonly string[] ProjectFileKinds =
    {
        "Drawings", "Field Reports", "Site Visit Reports", "Hardware Lists", "RFQs", "RFIs",
        "Estimates", "Invoices", "Work Orders", "Change Orders", "Purchase Orders", "Photos", "Other",
    };

    /// <summary>Folder for one kind of document of one project:
    /// files\Clients\&lt;client&gt;\&lt;PRJ number&gt; &lt;project name&gt;\&lt;kind&gt; (kind null = the project folder itself).</summary>
    public static string ProjectFolder(int projectId, string? kind)
    {
        using var db = new AppDbContext();
        var p = db.Projects.Include(x => x.Client).FirstOrDefault(x => x.Id == projectId);
        if (p == null) return JobFolder("(no client)", null, "Clients", kind);
        return JobFolder(p.Client?.Name ?? "(no client)", $"{p.NumberLabel} {p.Name}".Trim(), "Clients", kind);
    }

    /// <summary>Documents filed by client and project, one folder per kind of document:
    /// files\Clients\&lt;client&gt;\&lt;project&gt;\&lt;kind&gt; (or files\Vendors\&lt;vendor&gt;\&lt;kind&gt;).</summary>
    public static string JobFolder(string? client, string? project, string group = "Clients", string? kind = null)
    {
        static string Clean(string s)
        {
            var bad = Path.GetInvalidFileNameChars();
            var c = new string(s.Trim().Select(ch => bad.Contains(ch) ? '-' : ch).ToArray()).Trim(' ', '.');
            return c.Length > 60 ? c[..60].Trim() : c;
        }
        var folder = Path.Combine(FilesFolder, group, string.IsNullOrWhiteSpace(client) ? "(no name)" : Clean(client));
        if (!string.IsNullOrWhiteSpace(project)) folder = Path.Combine(folder, Clean(project));
        if (!string.IsNullOrWhiteSpace(kind)) folder = Path.Combine(folder, Clean(kind));
        Directory.CreateDirectory(folder);
        return folder;
    }

    public static string PdfFolder
    {
        get
        {
            var folder = Path.Combine(DataFolder, "pdf");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public const string DatabaseName = "mettleshopmanager.db";
    public static string DbPath => DatabaseIn(DataFolder);
    /// <summary>The database file in a data folder (whether or not it exists yet).</summary>
    public static string DatabaseIn(string folder) => PreviousName.DatabaseIn(folder);
    public static bool HasDatabase(string folder) => File.Exists(DatabaseIn(folder));

    // ---- All-or-nothing batches ----
    // Inside AppDbContext.Batch(...), every "new AppDbContext()" (in any class) shares one
    // connection and one transaction, so a multi-step action (receive a PO, complete a make
    // order, a recurring invoice run...) is saved completely or not at all.
    [ThreadStatic] private static Microsoft.Data.Sqlite.SqliteConnection? _batchConnection;
    [ThreadStatic] private static Microsoft.Data.Sqlite.SqliteTransaction? _batchTransaction;

    public static bool InBatch => _batchTransaction != null;

    public AppDbContext()
    {
        if (_batchTransaction != null) Database.UseTransaction(_batchTransaction);
    }

    /// <summary>Runs <paramref name="work"/> as one transaction. Any exception rolls everything back and is re-thrown.
    /// Nested calls simply join the outer batch.</summary>
    public static T Batch<T>(Func<T> work)
    {
        if (_batchTransaction != null) return work();
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection(ConnectionString);
        conn.Open();
        using var tx = conn.BeginTransaction(deferred: false); // take the write lock up front
        _batchConnection = conn;
        _batchTransaction = tx;
        try
        {
            var result = work();
            tx.Commit();
            return result;
        }
        catch
        {
            try { tx.Rollback(); } catch { }
            throw;
        }
        finally
        {
            _batchTransaction = null;
            _batchConnection = null;
        }
    }

    public static void Batch(Action work) => Batch<bool>(() => { work(); return true; });

    /// <summary>Default Timeout: how long a save waits (seconds) when another PC is writing at that moment.</summary>
    public static string ConnectionString => $"Data Source={DbPath};Default Timeout=30";

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (_batchConnection != null) options.UseSqlite(_batchConnection);
        else options.UseSqlite(ConnectionString);
    }

    // ---- Edit-conflict stamps ----
    /// <summary>Identifies this running copy of the program (stamped on records it saves).</summary>
    public static string SessionId { get; } = Guid.NewGuid().ToString("N")[..12];
    public static string MachineName { get; } = SafeMachineName();
    /// <summary>This PC and Windows account, e.g. "OFFICE-PC\ryan".</summary>
    public static string ThisPc { get; } = MachineName + "\\" + SafeUserName();
    private static string SafeUserName() { try { return Environment.UserName; } catch { return ""; } }
    private static string SafeMachineName() { try { return Environment.MachineName; } catch { return "this PC"; } }

    private static readonly HashSet<string> NotAnEdit = new() { "QuantityOnHand", "MakeReceived" };

    private void StampVersions()
    {
        var who = string.IsNullOrWhiteSpace(CurrentUserName) ? MachineName : $"{CurrentUserName} on {MachineName}";
        foreach (var e in ChangeTracker.Entries<IVersioned>())
        {
            if (e.State == EntityState.Modified &&
                e.Properties.Where(p => p.IsModified).All(p => NotAnEdit.Contains(p.Metadata.Name)))
                continue; // stock counts moving is not someone editing the record
            if (e.State == EntityState.Added || e.State == EntityState.Modified)
            {
                if (e.State == EntityState.Modified) e.Entity.Version++;
                e.Entity.ChangedBy = who;
                e.Entity.ChangedSession = SessionId;
                e.Entity.ChangedAt = DateTime.Now;
            }
        }
    }

    // ---- Numbers ----
    /// <summary>Numbers already used in a series, including records sitting in the trash, so a deleted
    /// record's number is never handed out again (restoring it would otherwise make a duplicate).
    /// Series: "WorkOrder", "Project", "PurchaseOrder", "Rfq", "Rfi".</summary>
    public HashSet<int> UsedNumbers(string series)
    {
        var live = series switch
        {
            "WorkOrder" => WorkOrders.Select(x => x.Number).ToList(),
            "Project" => Projects.Select(x => x.Number).ToList(),
            "PurchaseOrder" => PurchaseOrders.Select(x => x.Number).ToList(),
            "Rfq" => Rfqs.Select(x => x.Number).ToList(),
            "Rfi" => Rfis.Select(x => x.Number).ToList(),
            _ => throw new ArgumentException("Unknown number series " + series),
        };
        var set = live.ToHashSet();
        foreach (var n in TrashedNumbers(series, null)) set.Add(n);
        return set;
    }

    /// <summary>Invoice or estimate numbers in use (live + trash).</summary>
    public HashSet<int> UsedNumbers(DocType type)
    {
        var set = Documents.Where(d => d.Type == type).Select(d => d.Number).ToList().ToHashSet();
        foreach (var n in TrashedNumbers("Document", type)) set.Add(n);
        return set;
    }

    /// <summary>Change order numbers in use on one project (live + trash).</summary>
    public HashSet<int> UsedChangeOrderNumbers(int projectId)
    {
        var set = ChangeOrders.Where(c => c.ProjectId == projectId).Select(c => c.Number).ToList().ToHashSet();
        foreach (var n in TrashedNumbers("ChangeOrder", null, projectId)) set.Add(n);
        return set;
    }

    private IEnumerable<int> TrashedNumbers(string kind, DocType? type, int? projectId = null)
    {
        var list = new List<int>();
        List<string> jsons;
        try { jsons = Trash.Where(t => t.Kind == kind).Select(t => t.Json).ToList(); }
        catch { return list; }
        foreach (var j in jsons)
        {
            try
            {
                using var doc = JsonDocument.Parse(j);
                var root = doc.RootElement;
                if (!root.TryGetProperty("Number", out var num) || !num.TryGetInt32(out var n)) continue;
                if (projectId is int pid && (!root.TryGetProperty("ProjectId", out var pr) || !pr.TryGetInt32(out var p) || p != pid)) continue;
                if (type is DocType want)
                {
                    if (!root.TryGetProperty("Type", out var t)) continue;
                    var isType = t.ValueKind == JsonValueKind.Number ? t.GetInt32() == (int)want
                        : string.Equals(t.GetString(), want.ToString(), StringComparison.OrdinalIgnoreCase);
                    if (!isType) continue;
                }
                list.Add(n);
            }
            catch { }
        }
        return list;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var et in modelBuilder.Model.GetEntityTypes().Where(t => typeof(IVersioned).IsAssignableFrom(t.ClrType)).ToList())
            modelBuilder.Entity(et.ClrType).Property(nameof(IVersioned.Version)).IsConcurrencyToken();

        modelBuilder.Entity<Document>()
            .HasMany(d => d.Items)
            .WithOne(i => i.Document!)
            .HasForeignKey(i => i.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Document>()
            .HasMany(d => d.Payments)
            .WithOne(p => p.Document!)
            .HasForeignKey(p => p.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Document>()
            .HasMany(d => d.Attachments)
            .WithOne(a => a.Document!)
            .HasForeignKey(a => a.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Document>()
            .HasOne(d => d.Client)
            .WithMany()
            .HasForeignKey(d => d.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Document>()
            .Property(d => d.Type)
            .HasConversion<string>();

        // ---- Projects ----
        modelBuilder.Entity<Project>()
            .HasMany(p => p.Tasks)
            .WithOne(t => t.Project!)
            .HasForeignKey(t => t.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Project>()
            .HasMany(p => p.Attachments)
            .WithOne(a => a.Project!)
            .HasForeignKey(a => a.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Project>()
            .HasOne(p => p.Client)
            .WithMany()
            .HasForeignKey(p => p.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        // A task's predecessor is another task in the same project; don't cascade-delete
        // the whole project chain if a predecessor is removed, just clear the link.
        modelBuilder.Entity<ProjectTask>()
            .HasOne(t => t.DependsOnTask)
            .WithMany()
            .HasForeignKey(t => t.DependsOnTaskId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---- Work Orders ----
        modelBuilder.Entity<WorkOrder>()
            .HasOne(w => w.Client)
            .WithMany()
            .HasForeignKey(w => w.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<WorkOrder>()
            .HasOne(w => w.Project)
            .WithMany()
            .HasForeignKey(w => w.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);

        // ---- Inventory & Engineering ----
        modelBuilder.Entity<Part>()
            .HasOne(p => p.Vendor)
            .WithMany()
            .HasForeignKey(p => p.VendorId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<HousePart>()
            .HasMany(h => h.BomItems)
            .WithOne(b => b.HousePart!)
            .HasForeignKey(b => b.HousePartId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<BomItem>()
            .HasOne(b => b.ComponentPart)
            .WithMany()
            .HasForeignKey(b => b.ComponentPartId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<BomItem>()
            .HasOne(b => b.ComponentHousePart)
            .WithMany()
            .HasForeignKey(b => b.ComponentHousePartId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<InventoryTransaction>()
            .HasOne(t => t.Part)
            .WithMany()
            .HasForeignKey(t => t.PartId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<InventoryTransaction>()
            .HasOne(t => t.HousePart)
            .WithMany()
            .HasForeignKey(t => t.HousePartId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<PurchaseOrder>()
            .HasMany(po => po.Items)
            .WithOne(i => i.PurchaseOrder!)
            .HasForeignKey(i => i.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PurchaseOrder>()
            .HasOne(po => po.Vendor)
            .WithMany()
            .HasForeignKey(po => po.VendorId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<PurchaseOrderItem>()
            .HasOne(i => i.Part)
            .WithMany()
            .HasForeignKey(i => i.PartId)
            .OnDelete(DeleteBehavior.SetNull);

        // ---- Manufacturing Time Estimator ----
        modelBuilder.Entity<TimeEstimate>()
            .HasMany(e => e.Items)
            .WithOne(i => i.TimeEstimate!)
            .HasForeignKey(i => i.TimeEstimateId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TimeEstimate>()
            .HasOne(e => e.Client)
            .WithMany()
            .HasForeignKey(e => e.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        // The item snapshots the component's fields at add-time, so deleting a library
        // component later just clears the link, not the historical estimate line.
        modelBuilder.Entity<TimeEstimateItem>()
            .HasOne(i => i.Component)
            .WithMany()
            .HasForeignKey(i => i.ComponentId)
            .OnDelete(DeleteBehavior.SetNull);

        // ---- Financial Tracking ----
        modelBuilder.Entity<Expense>()
            .HasOne(e => e.Vendor)
            .WithMany()
            .HasForeignKey(e => e.VendorId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Expense>()
            .HasOne(e => e.Client)
            .WithMany()
            .HasForeignKey(e => e.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Expense>()
            .HasOne(e => e.Document)
            .WithMany()
            .HasForeignKey(e => e.DocumentId)
            .OnDelete(DeleteBehavior.SetNull);

        // ---- Payroll ----
        modelBuilder.Entity<TimeClockEntry>()
            .HasOne(t => t.Employee)
            .WithMany()
            .HasForeignKey(t => t.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TimeChange>().HasIndex(c => c.Status);
        modelBuilder.Entity<TimeChange>().HasIndex(c => c.EntryId);

        modelBuilder.Entity<MileageEntry>()
            .HasOne(m => m.Employee)
            .WithMany()
            .HasForeignKey(m => m.EmployeeId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<PayrollRun>()
            .HasMany(r => r.Items)
            .WithOne(i => i.PayrollRun!)
            .HasForeignKey(i => i.PayrollRunId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PayrollRunItem>()
            .HasOne(i => i.Employee)
            .WithMany()
            .HasForeignKey(i => i.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---- Login / users ----
        modelBuilder.Entity<User>()
            .HasOne(u => u.Employee)
            .WithMany()
            .HasForeignKey(u => u.EmployeeId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        // ---- RFQs / RFIs / reservations ----
        modelBuilder.Entity<Rfq>().HasMany(r => r.Items).WithOne(i => i.Rfq!).HasForeignKey(i => i.RfqId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Rfq>().HasMany(r => r.Vendors).WithOne(v => v.Rfq!).HasForeignKey(v => v.RfqId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Rfq>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Rfi>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<PartReservation>().HasOne(r => r.Part).WithMany().HasForeignKey(r => r.PartId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<PartReservation>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.SetNull);

        // ---- Work order details / time charged to jobs ----
        modelBuilder.Entity<WorkOrder>().HasMany(w => w.Tasks).WithOne(t => t.WorkOrder!).HasForeignKey(t => t.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WorkOrder>().HasMany(w => w.Photos).WithOne(p => p.WorkOrder!).HasForeignKey(p => p.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WorkOrder>().HasOne(w => w.MakeHousePart).WithMany().HasForeignKey(w => w.MakeHousePartId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TimeClockEntry>().HasOne(t => t.WorkOrder).WithMany().HasForeignKey(t => t.WorkOrderId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TimeClockEntry>().HasOne(t => t.Project).WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.SetNull);

        // ---- Document links ----
        modelBuilder.Entity<Document>().HasOne(d => d.Project).WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Document>().HasOne(d => d.WorkOrder).WithMany().HasForeignKey(d => d.WorkOrderId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Expense>().HasOne(e => e.Project).WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Expense>().HasOne<PurchaseOrder>().WithMany().HasForeignKey(e => e.PurchaseOrderId).OnDelete(DeleteBehavior.SetNull);

        // ---- Change orders and progress billing ----
        modelBuilder.Entity<Project>().HasMany(p => p.ChangeOrders).WithOne(c => c.Project!).HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ChangeOrder>().HasMany(c => c.Items).WithOne(i => i.ChangeOrder!).HasForeignKey(i => i.ChangeOrderId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Project>().HasMany(p => p.BillingLines).WithOne(l => l.Project!).HasForeignKey(l => l.ProjectId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DocItem>().HasOne<ProjectBillingLine>().WithMany().HasForeignKey(i => i.BillingLineId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<DocItem>().HasOne<ChangeOrder>().WithMany().HasForeignKey(i => i.ChangeOrderId).OnDelete(DeleteBehavior.SetNull);

        // ---- System types ----
        modelBuilder.Entity<FabricationComponent>().HasOne(c => c.SystemType).WithMany().HasForeignKey(c => c.SystemTypeId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<FabricationComponent>().HasMany(c => c.Operations).WithOne(o => o.Component!).HasForeignKey(o => o.ComponentId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<FabricationComponent>().Navigation(c => c.Operations).AutoInclude();
        modelBuilder.Entity<TimeEstimate>().HasOne(t => t.SystemType).WithMany().HasForeignKey(t => t.SystemTypeId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TimeEstimate>().HasOne(t => t.Project).WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.SetNull);

        // ---- Assemblies ----
        modelBuilder.Entity<Assembly>().HasMany(a => a.Components).WithOne(c => c.Assembly!).HasForeignKey(c => c.AssemblyId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Assembly>().HasMany(a => a.Tasks).WithOne(t => t.Assembly!).HasForeignKey(t => t.AssemblyId).OnDelete(DeleteBehavior.Cascade);
        // Deleting a library component removes it from any assembly that uses it.
        modelBuilder.Entity<AssemblyComponent>().HasOne(c => c.Component).WithMany().HasForeignKey(c => c.ComponentId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Project>().HasMany(p => p.Assemblies).WithOne(a => a.Project!).HasForeignKey(a => a.ProjectId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Project>().HasMany(p => p.Components).WithOne(c => c.Project!).HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ProjectAssembly>().HasOne<Assembly>().WithMany().HasForeignKey(a => a.AssemblyId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ProjectComponent>().HasOne(c => c.ProjectAssembly).WithMany().HasForeignKey(c => c.ProjectAssemblyId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ProjectComponent>().HasOne<FabricationComponent>().WithMany().HasForeignKey(c => c.ComponentId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<PartDocument>().HasOne(d => d.Part).WithMany().HasForeignKey(d => d.PartId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<PartDocument>().HasOne(d => d.HousePart).WithMany().HasForeignKey(d => d.HousePartId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<InventoryTransaction>().HasOne<PurchaseOrder>().WithMany().HasForeignKey(t => t.PurchaseOrderId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<PurchaseOrder>().HasOne(o => o.Project).WithMany().HasForeignKey(o => o.ProjectId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ProjectTask>().HasOne(t => t.ProjectAssembly).WithMany().HasForeignKey(t => t.ProjectAssemblyId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Employee>().HasOne(e => e.Supervisor).WithMany().HasForeignKey(e => e.SupervisorId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<AssemblyHardware>().HasOne(h => h.Assembly).WithMany(a => a.Hardware).HasForeignKey(h => h.AssemblyId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AssemblyHardware>().HasOne(h => h.Part).WithMany().HasForeignKey(h => h.PartId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Project>().HasMany(p => p.Hardware).WithOne(h => h.Project!).HasForeignKey(h => h.ProjectId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ProjectHardware>().HasOne(h => h.ProjectAssembly).WithMany().HasForeignKey(h => h.ProjectAssemblyId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<ProjectHardware>().HasOne<Part>().WithMany().HasForeignKey(h => h.PartId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<AssemblyChild>().HasOne(c => c.Assembly).WithMany(a => a.SubAssemblies).HasForeignKey(c => c.AssemblyId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AssemblyChild>().HasOne(c => c.ChildAssembly).WithMany().HasForeignKey(c => c.ChildAssemblyId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SystemTypeAssembly>().HasOne(x => x.SystemType).WithMany(s => s.Assemblies).HasForeignKey(x => x.SystemTypeId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SystemTypeAssembly>().HasOne(x => x.Assembly).WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ProjectTask>().HasOne(t => t.ProjectComponent).WithMany().HasForeignKey(t => t.ProjectComponentId).OnDelete(DeleteBehavior.SetNull);
    }

    // ------------------------------------------------------------------
    // Activity log + trash
    // ------------------------------------------------------------------

    // Records that go to the trash when deleted (with their child rows), and their friendly names.
    private static readonly Dictionary<Type, string> TrashKinds = new()
    {
        [typeof(Document)] = "Document",
        [typeof(WorkOrder)] = "Work order",
        [typeof(Client)] = "Client",
        [typeof(Expense)] = "Expense",
        [typeof(Employee)] = "Employee",
        [typeof(Project)] = "Project",
        [typeof(PurchaseOrder)] = "Purchase order",
        [typeof(Vendor)] = "Vendor",
        [typeof(Part)] = "Part",
        [typeof(HousePart)] = "House part",
        [typeof(Rfq)] = "RFQ",
        [typeof(Rfi)] = "RFI",
        [typeof(ChangeOrder)] = "Change order",
        [typeof(TimeEstimate)] = "Time estimate",
        [typeof(Assembly)] = "Assembly",
    };

    // Top-level records worth a line in the activity log (child rows like line items are skipped).
    private static readonly Dictionary<Type, string> LoggedKinds = new(TrashKinds)
    {
        [typeof(Payment)] = "Payment",
        [typeof(User)] = "User",
        [typeof(Company)] = "Company information",
        [typeof(PriceListItem)] = "Price list item",
        [typeof(PayrollRun)] = "Payroll run",
        [typeof(MileageEntry)] = "Mileage entry",
        [typeof(TimeClockEntry)] = "Time clock entry",
        [typeof(TimeChange)] = "Time change",
        [typeof(PartReservation)] = "Reservation",
        [typeof(Backorder)] = "Backorder",
        [typeof(FabricationComponent)] = "Component",
        [typeof(SystemType)] = "System type",
    };

    public static JsonSerializerOptions TrashJson { get; } = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        WriteIndented = false,
    };

    public static string Describe(object e) => e switch
    {
        Document d => $"{d.Type} #{d.Number}" + (string.IsNullOrWhiteSpace(d.CustomerName) ? "" : $" ({d.CustomerName})"),
        WorkOrder w => $"Work order #{w.Number}" + (string.IsNullOrWhiteSpace(w.Job) ? "" : $" ({w.Job})"),
        Client c => string.IsNullOrWhiteSpace(c.Company) ? c.Contact : c.Company,
        Expense x => $"{x.Date:d} {x.Amount:C} {x.Description}".Trim(),
        Employee em => em.Name,
        Project p => p.Name,
        PurchaseOrder po => $"PO #{po.Number}",
        Vendor v => v.Name,
        Part pt => pt.ToString(),
        HousePart hp => string.IsNullOrWhiteSpace(hp.PartNumber) ? hp.Name : $"{hp.PartNumber} - {hp.Name}",
        Rfq r => $"RFQ #{r.Number}" + (string.IsNullOrWhiteSpace(r.Subject) ? "" : $" ({r.Subject})"),
        Rfi r => $"RFI #{r.Number}" + (string.IsNullOrWhiteSpace(r.Subject) ? "" : $" ({r.Subject})"),
        ChangeOrder c => c.NumberLabel + (string.IsNullOrWhiteSpace(c.Title) ? "" : $" ({c.Title})"),
        TimeEstimate t => t.Name,
        Assembly asm => asm.Name,
        SystemType st => st.Name,
        Payment pay => $"{pay.Amount:C}",
        User u => u.Username,
        PriceListItem pl => pl.Description,
        TimeChange tc => $"{tc.Employee}, {tc.Before} -> {tc.After}",
        PayrollRun pr => $"Payroll run {pr.Id}",
        MileageEntry m => $"{m.Date:d} {m.Miles} mi",
        PartReservation pr2 => $"{pr2.Qty} reserved",
        Backorder bo => $"{bo.OriginalQty:0.###} backordered ({bo.Reference})",
        FabricationComponent fc => fc.Name,
        _ => e.GetType().Name,
    };

    public override int SaveChanges()
    {
        ChangeTracker.DetectChanges();
        StampVersions();
        if (!SuppressTracking)
        {
            try { TrackChanges(); } catch { /* logging/trash must never block a save */ }
        }
        UnlinkTasksOfDeletedProjects();
        return base.SaveChanges();
    }

    // A project's tasks can depend on each other (Restrict), which makes SQLite refuse the
    // cascade when the project is deleted. Clear those links first (the trash copy keeps them).
    private void UnlinkTasksOfDeletedProjects()
    {
        var ids = ChangeTracker.Entries<Project>().Where(e => e.State == EntityState.Deleted).Select(e => e.Entity.Id).ToList();
        if (ids.Count == 0) return;
        // Rows not loaded here: clear their links in the database directly. (Loading them and
        // clearing the property isn't enough: EF orders the cascade deletes by the links the rows
        // had when loaded, and two tasks that wait on each other have no valid order.)
        var sql = "UPDATE \"ProjectTasks\" SET \"DependsOnTaskId\" = NULL WHERE \"ProjectId\" IN (" + string.Join(",", ids) + ")"; // ids are ints
        Database.ExecuteSqlRaw(sql);
        // Rows already loaded: forget the link as if it had never been there.
        foreach (var e in ChangeTracker.Entries<ProjectTask>().Where(e => ids.Contains(e.Entity.ProjectId)).ToList())
        {
            var dep = e.Property(t => t.DependsOnTaskId);
            dep.CurrentValue = null;
            dep.OriginalValue = null;
        }
    }

    private static readonly HashSet<string> SignInFields = new()
        { "LastLoginAt", "FailedLogins", "LockedUntil", "RecoveryFailures", "RecoveryLockedUntil" };

    /// <summary>Adds a line to the activity log without touching anything else.</summary>
    public static void LogActivity(string who, string text)
    {
        try
        {
            using var db = new AppDbContext { SuppressTracking = true };
            db.ActivityLog.Add(new ActivityLogEntry { At = DateTime.Now, User = who, Text = text });
            db.SaveChanges();
        }
        catch { }
    }

    private void TrackChanges()
    {
        ChangeTracker.DetectChanges();
        var entries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => LoggedKinds.ContainsKey(e.Entity.GetType()))
            // Sign-in bookkeeping (last login, wrong-password counts, lockouts) is not worth a log line;
            // lockouts get their own line from the login screen.
            .Where(e => !(e.State == EntityState.Modified && e.Properties.Where(p => p.IsModified).All(p => SignInFields.Contains(p.Metadata.Name))))
            .ToList();
        if (entries.Count == 0) return;

        var user = CurrentUserName;
        foreach (var e in entries)
        {
            var type = e.Entity.GetType();
            var kind = LoggedKinds[type];
            var label = Describe(e.Entity);
            var verb = e.State switch
            {
                EntityState.Added => "Added",
                EntityState.Deleted => "Deleted",
                _ => "Updated",
            };

            if (e.State == EntityState.Deleted && TrashKinds.ContainsKey(type))
            {
                var json = SnapshotForTrash(type, e);
                if (json != null)
                {
                    var friendly = e.Entity is Document doc ? doc.Type.ToString() : TrashKinds[type];
                    Trash.Add(new TrashItem
                    {
                        Kind = type.Name,
                        KindLabel = friendly,
                        Label = label,
                        Json = json,
                        DeletedAt = DateTime.Now,
                        DeletedBy = user,
                    });
                }
            }

            var text = type == typeof(Company) ? $"{verb} company information" : $"{verb} {Lower(kind)}: {label}";
            if (e.Entity is Document d2) text = $"{verb} {d2.Type.ToString().ToLowerInvariant()}: {label}";
            // Status changes are spelled out (e.g. estimate Draft -> Sent -> Approved).
            if (e.State == EntityState.Modified && e.Metadata.FindProperty("Status") != null)
            {
                var st = e.Property("Status");
                if (st.IsModified && !Equals(st.OriginalValue, st.CurrentValue))
                    text += $" (status {st.OriginalValue} -> {st.CurrentValue})";
            }
            ActivityLog.Add(new ActivityLogEntry { At = DateTime.Now, User = user, Text = text });
        }
    }

    private static string Lower(string kind) => kind.All(c => !char.IsLetter(c) || char.IsUpper(c)) ? kind : kind.ToLowerInvariant();

    // Loads the record fresh from the database together with its owned child collections
    // (line items, payments, tasks...) so the trash copy can be restored in full.
    private static string? SnapshotForTrash(Type type, EntityEntry entry)
    {
        var key = entry.Properties.First(p => p.Metadata.IsPrimaryKey()).OriginalValue;
        if (key is not int id || id == 0) return null;

        using var ctx = new AppDbContext();
        var entity = ctx.Find(type, id);
        if (entity == null) return null;
        foreach (var nav in ctx.Entry(entity).Collections)
            nav.Load();
        if (entity is Project project)   // change orders come back with their lines
            foreach (var c in project.ChangeOrders) ctx.Entry(c).Collection(x => x.Items).Load();
        return JsonSerializer.Serialize(entity, type, TrashJson);
    }

    /// <summary>Puts a trashed record (and its child rows) back. Returns an error message, or null on success.</summary>
    /// <summary>Set by <see cref="RestoreFromTrash"/> when the restored record had to take a new number.</summary>
    public static string? LastRestoreNote { get; private set; }

    public static string? RestoreFromTrash(int trashId)
    {
        LastRestoreNote = null;
        using var db = new AppDbContext { SuppressTracking = true };
        var t = db.Trash.Find(trashId);
        if (t == null) return "That item is no longer in the trash.";

        var type = typeof(AppDbContext).Assembly.GetTypes().FirstOrDefault(x => x.Namespace == "MettleShopManager.Models" && x.Name == t.Kind);
        if (type == null) return "Unknown record type.";

        var entity = JsonSerializer.Deserialize(t.Json, type, TrashJson);
        if (entity == null) return "The saved copy could not be read.";

        var et = db.Model.FindEntityType(type)!;
        var idProp = type.GetProperty("Id")!;
        if (db.Find(type, idProp.GetValue(entity)!) != null)
            return "A record with the same ID already exists, so this one can't be restored.";

        // Any optional link to a record that no longer exists is cleared; a required one blocks the restore.
        string? problem = FixForeignKeys(db, et, entity);
        if (problem != null) return problem;
        // Rows coming back together (e.g. a task that depends on another task of the same project).
        var restoring = new HashSet<(Type, object)>();
        foreach (var nav in et.GetNavigations().Where(n => n.IsCollection))
            if (type.GetProperty(nav.Name)?.GetValue(entity) is System.Collections.IEnumerable kids0)
                foreach (var k in kids0)
                    if (k.GetType().GetProperty("Id")?.GetValue(k) is object kid) restoring.Add((k.GetType(), kid));

        foreach (var nav in et.GetNavigations().Where(n => n.IsCollection))
        {
            if (type.GetProperty(nav.Name)?.GetValue(entity) is System.Collections.IEnumerable children)
                foreach (var child in children)
                {
                    var childEt = db.Model.FindEntityType(child.GetType());
                    if (childEt == null) continue;
                    foreach (var fk in childEt.GetForeignKeys().Where(f => f.PrincipalEntityType != et))
                    {
                        var v = fk.Properties[0].PropertyInfo?.GetValue(child);
                        if (v != null && restoring.Contains((fk.PrincipalEntityType.ClrType, v))) continue;
                        problem = FixForeignKey(db, fk, child);
                        if (problem != null) return problem;
                    }
                }
        }

        // Only FK ids are restored; drop any object references so EF doesn't try to insert duplicates.
        ClearReferenceNavigations(db, entity);
        foreach (var nav in et.GetNavigations().Where(n => n.IsCollection))
            if (type.GetProperty(nav.Name)?.GetValue(entity) is System.Collections.IEnumerable kids)
                foreach (var kid in kids) ClearReferenceNavigations(db, kid);

        // Tasks that wait on each other in a loop can't be inserted in any order: cut the loop.
        if (entity is Project proj)
        {
            var byId = proj.Tasks.Where(x => x.Id != 0).ToDictionary(x => x.Id);
            foreach (var task in proj.Tasks)
            {
                var seen = new HashSet<int>();
                for (var cur = task.DependsOnTaskId; cur is int c && byId.TryGetValue(c, out var next); cur = next.DependsOnTaskId)
                {
                    if (c == task.Id) { task.DependsOnTaskId = null; break; }
                    if (!seen.Add(c)) break;
                }
            }
        }

        // Records trashed before numbers were reserved may find their number given out since.
        if (type.GetProperty("Number") is { } numProp && numProp.PropertyType == typeof(int) && numProp.CanWrite)
        {
            var num = (int)numProp.GetValue(entity)!;
            HashSet<int>? used = entity switch
            {
                Document d => db.Documents.Where(x => x.Type == d.Type).Select(x => x.Number).ToList().ToHashSet(),
                WorkOrder => db.WorkOrders.Select(x => x.Number).ToList().ToHashSet(),
                Project => db.Projects.Select(x => x.Number).ToList().ToHashSet(),
                PurchaseOrder => db.PurchaseOrders.Select(x => x.Number).ToList().ToHashSet(),
                Rfq => db.Rfqs.Select(x => x.Number).ToList().ToHashSet(),
                Rfi => db.Rfis.Select(x => x.Number).ToList().ToHashSet(),
                ChangeOrder c => db.ChangeOrders.Where(x => x.ProjectId == c.ProjectId).Select(x => x.Number).ToList().ToHashSet(),
                _ => null,
            };
            if (used != null && used.Contains(num))
            {
                var next = num + 1;
                while (used.Contains(next)) next++;
                numProp.SetValue(entity, next);
                LastRestoreNote = $"Its number {num} had been used by another record since, so it came back as {next}.";
            }
        }

        db.Add(entity);
        db.Trash.Remove(t);
        db.ActivityLog.Add(new ActivityLogEntry { User = CurrentUserName, Text = $"Restored from trash: {t.KindLabel.ToLowerInvariant()} {t.Label}" });
        try { db.SaveChanges(); }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
        {
            return "It couldn't be put back: " + (ex.InnerException?.Message ?? ex.Message);
        }
        return null;
    }

    private static void ClearReferenceNavigations(AppDbContext db, object entity)
    {
        var et = db.Model.FindEntityType(entity.GetType());
        if (et == null) return;
        foreach (var nav in et.GetNavigations().Where(n => !n.IsCollection))
            nav.PropertyInfo?.SetValue(entity, null);
    }

    private static string? FixForeignKeys(AppDbContext db, Microsoft.EntityFrameworkCore.Metadata.IEntityType et, object entity)
    {
        foreach (var fk in et.GetForeignKeys())
        {
            var p = FixForeignKey(db, fk, entity);
            if (p != null) return p;
        }
        return null;
    }

    private static string? FixForeignKey(AppDbContext db, Microsoft.EntityFrameworkCore.Metadata.IForeignKey fk, object entity)
    {
        var prop = fk.Properties[0].PropertyInfo;
        if (prop == null) return null;
        var value = prop.GetValue(entity);
        if (value == null) return null;
        if (db.Find(fk.PrincipalEntityType.ClrType, value) != null) return null;
        if (!fk.IsRequired || Nullable.GetUnderlyingType(prop.PropertyType) != null)
        {
            prop.SetValue(entity, null);
            return null;
        }
        return $"It belongs to a {fk.PrincipalEntityType.ClrType.Name.ToLowerInvariant()} that has since been deleted. Restore that first.";
    }

    /// <summary>One-time preload of the original app's system types and estimator component list.
    /// Skips any component whose name already exists, so nothing you entered is duplicated.</summary>
    public static void SeedSystemsIfNeeded()
    {
        using var db = new AppDbContext { SuppressTracking = true };
        var co = db.Companies.Find(1);
        if (co == null) { co = new Company { Id = 1 }; db.Companies.Add(co); db.SaveChanges(); }
        if (co.SystemsSeeded) return;

        var systems = db.SystemTypes.ToList();
        int order = systems.Count;
        foreach (var name in SystemEstimator.DefaultSystems)
            if (!systems.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                var st = new SystemType { Name = name, SortOrder = order++ };
                db.SystemTypes.Add(st);
                systems.Add(st);
            }
        db.SaveChanges();

        var existing = db.FabricationComponents.Select(c => c.Name).ToList()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var d in SystemEstimator.DefaultComponents)
        {
            if (existing.Contains(d.Name)) continue;
            db.FabricationComponents.Add(new FabricationComponent
            {
                Name = d.Name, Group = d.Group, Style = d.Op, MinutesPerUnit = d.Min, QtyPer = d.QtyPer,
                Operations = SystemEstimator.DefaultOperations.TryGetValue(d.Name, out var ops)
                    ? ops.Select((o, i) => new ComponentOperation { Step = o.Step, MinutesPerPiece = o.Min, SortOrder = i }).ToList() : new(),
                ScalesBy = d.ScalesBy, StructuresOnly = d.StructOnly, OversizeOnly = d.Oversize, Notes = d.Note,
                SystemTypeId = string.IsNullOrEmpty(d.System) ? null : systems.First(s => s.Name == d.System).Id,
            });
        }
        co.SystemsSeeded = true;
        db.SaveChanges();
    }

    /// <summary>Removes trash older than 30 days.</summary>
    public static void PurgeOldTrash()
    {
        using var db = new AppDbContext { SuppressTracking = true };
        var cutoff = DateTime.Now.AddDays(-30);
        var old = db.Trash.Where(t => t.DeletedAt < cutoff).ToList();
        if (old.Count == 0) return;
        db.Trash.RemoveRange(old);
        db.SaveChanges();
    }
}
