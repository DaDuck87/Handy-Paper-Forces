using System;
using System.IO;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Data;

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
    public DbSet<ProjectAttachment> ProjectAttachments => Set<ProjectAttachment>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<HousePart> HouseParts => Set<HousePart>();
    public DbSet<BomItem> BomItems => Set<BomItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<FabricationComponent> FabricationComponents => Set<FabricationComponent>();
    public DbSet<TimeEstimate> TimeEstimates => Set<TimeEstimate>();
    public DbSet<TimeEstimateItem> TimeEstimateItems => Set<TimeEstimateItem>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<TimeClockEntry> TimeClockEntries => Set<TimeClockEntry>();
    public DbSet<MileageEntry> MileageEntries => Set<MileageEntry>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollRunItem> PayrollRunItems => Set<PayrollRunItem>();
    public DbSet<User> Users => Set<User>();

    public static string DefaultDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "HandyPaperForces");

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

    public static string PdfFolder
    {
        get
        {
            var folder = Path.Combine(DataFolder, "pdf");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string DbPath => Path.Combine(DataFolder, "handypaperforces.db");

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        options.UseSqlite($"Data Source={DbPath}");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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
    }
}
