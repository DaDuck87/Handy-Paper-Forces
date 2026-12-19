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

    public static string DataFolder
    {
        get
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "HandyPaperForces");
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
            .HasOne(d => d.Client)
            .WithMany()
            .HasForeignKey(d => d.ClientId)
            .OnDelete(DeleteBehavior.SetNull);

        // Store enums and decimals in SQLite-friendly forms.
        modelBuilder.Entity<Document>()
            .Property(d => d.Type)
            .HasConversion<string>();
    }
}
