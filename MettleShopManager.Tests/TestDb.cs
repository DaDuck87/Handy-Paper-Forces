using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)] // the program keeps one data folder at a time

namespace MettleShopManager.Tests;

/// <summary>
/// A throwaway data folder with a freshly created, fully upgraded database. Every test class that
/// derives from this gets its own; it is deleted afterwards. The user's real data is never touched.
/// </summary>
public abstract class TestDb : IDisposable
{
    protected string Root { get; }

    protected TestDb(string? folderName = null)
    {
        // Same number/date/currency formatting as a US-English Windows PC, whatever machine runs the tests.
        var us = new System.Globalization.CultureInfo("en-US");
        System.Globalization.CultureInfo.CurrentCulture = us;
        System.Globalization.CultureInfo.CurrentUICulture = us;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = us;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = us;
        Root = Path.Combine(Path.GetTempPath(), "msm-tests", folderName ?? Guid.NewGuid().ToString("N"));
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
        Directory.CreateDirectory(Root);
        AppConfig.TestRoot = Root;
        AppDbContext.CurrentUserName = "tester";
        CurrentSession.CurrentUser = null;
        EditConflict.AnswerOverwrite = false;
        EditConflict.Asked = 0;
        using (var db = new AppDbContext()) db.Database.Migrate();
        DatabaseHealth.UseRollbackJournal(AppDbContext.DbPath);
        using (var db = new AppDbContext())
            if (!db.Companies.Any()) { db.Companies.Add(new Company { Id = 1, Name = "Handy Force LLC" }); db.SaveChanges(); }
        Paper.Setup();
    }

    protected static AppDbContext Db() => new();

    protected static User AddUser(string name, string role = "Admin", string password = "correct horse", bool active = true)
    {
        using var db = Db();
        var u = new User { Username = name, Role = role, Active = active, PasswordHash = AuthService.HashPassword(password) };
        db.Users.Add(u); db.SaveChanges();
        return u;
    }

    protected static Document AddDoc(DocType type, int number, string customer = "Acme", decimal rate = 100, decimal qty = 1,
        DateTime? date = null, DateTime? due = null, int? clientId = null, int? projectId = null, string status = "Draft", decimal taxRate = 0,
        params decimal[] payments)
    {
        using var db = Db();
        var d = new Document { Type = type, Number = number, CustomerName = customer, Date = date ?? DateTime.Today, Due = due,
            ClientId = clientId, ProjectId = projectId, Status = status, TaxRate = taxRate, TaxOption = taxRate > 0 ? "Tax" : "No Tax" };
        d.Items.Add(new DocItem { Category = "Labor / Service", Description = "Work", Qty = qty, Rate = rate });
        foreach (var p in payments) d.Payments.Add(new Payment { Amount = p, Date = date ?? DateTime.Today });
        db.Documents.Add(d); db.SaveChanges();
        return d;
    }

    public virtual void Dispose()
    {
        SqliteConnection.ClearAllPools();
        AppConfig.TestRoot = null;
        try { Directory.Delete(Root, true); } catch { }
        GC.SuppressFinalize(this);
    }
}
