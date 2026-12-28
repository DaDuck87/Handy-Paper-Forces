using System.IO.Compression;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace HandyPaperForces.Tests;

/// <summary>Saved sign-ins, who backs up shared data, protected backups, and role limits on records.</summary>
public class SecurityTests : TestDb
{
    private string CodeFile => Path.Combine(Root, "signin.txt");

    // ---- Keep me logged in ----
    [Fact]
    public void A_saved_sign_in_works_until_it_expires()
    {
        var u = AddUser("Owner");
        RememberedSignInService.Remember(u.Id);
        Assert.Equal(u.Id, RememberedSignInService.Find()!.Id);
        using (var db = Db()) Assert.DoesNotContain(File.ReadAllText(CodeFile), db.RememberedSignIns.Single().TokenHash);
        Assert.Null(RememberedSignInService.Find(DateTime.Now.AddDays(31)));
        Assert.False(File.Exists(CodeFile));
    }

    [Fact]
    public void A_user_number_or_a_made_up_code_signs_nobody_in()
    {
        var u = AddUser("Owner");
        var old = Path.Combine(Root, "remembered-user.txt");
        File.WriteAllText(old, u.Id.ToString());
        Assert.Null(RememberedSignInService.Find());
        Assert.False(File.Exists(old));
        File.WriteAllText(CodeFile, u.Id.ToString());
        Assert.Null(RememberedSignInService.Find());
    }

    [Fact]
    public void A_saved_sign_in_copied_to_another_pc_does_not_work()
    {
        RememberedSignInService.Remember(AddUser("Owner").Id);
        using (var db = Db()) { db.RememberedSignIns.Single().Pc = "OTHER\\pc"; db.SaveChanges(); }
        Assert.Null(RememberedSignInService.Find());
    }

    [Theory]
    [InlineData("forget")] [InlineData("password")] [InlineData("role")] [InlineData("inactive")] [InlineData("admin reset")] [InlineData("recovery")]
    public void Saved_sign_ins_are_cancelled(string how)
    {
        var admin = AddUser("Owner");
        var u = AddUser("Second");
        CurrentSession.CurrentUser = admin;
        RememberedSignInService.Remember(u.Id);
        var code = File.ReadAllText(CodeFile);
        UserEditViewModel Edit() { using var db = Db(); return new UserEditViewModel(db.Users.Single(x => x.Id == u.Id)); }
        switch (how)
        {
            case "forget": RememberedSignInService.Forget(); break;
            case "password": Assert.Null(LoginViewModel.ChangePassword(u.Id, "correct horse", "new password", "new password")); break;
            case "role": { var vm = Edit(); vm.Role = "Standard"; Assert.Null(vm.Save("", "")); break; }
            case "inactive": { var vm = Edit(); vm.Active = false; Assert.Null(vm.Save("", "")); break; }
            case "admin reset": Assert.Null(Edit().Save("new password", "new password")); break;
            case "recovery": Assert.Null(RecoveryService.ResetPassword("Second", RecoveryService.CreateKey(), "new password", "new password")); break;
        }
        File.WriteAllText(CodeFile, code);   // even if someone kept a copy of the file
        Assert.Null(RememberedSignInService.Find());
    }

    [Fact]
    public void Editing_a_user_without_changing_access_keeps_their_sign_in()
    {
        var u = AddUser("Owner");
        CurrentSession.CurrentUser = u;
        RememberedSignInService.Remember(u.Id);
        Assert.Null(new UserEditViewModel(u) { Username = "Boss" }.Save("", ""));
        Assert.NotNull(RememberedSignInService.Find());
    }

    // ---- One PC backs up shared data ----
    private void Share()
    {
        var shared = Path.Combine(Root, "Shared drive");
        Directory.CreateDirectory(shared);
        SqliteConnection.ClearAllPools();
        File.Copy(AppDbContext.DbPath, Path.Combine(shared, "handypaperforces.db"));
        AppConfig.SetCustomDataRoot(shared);
    }

    private static void SetCompany(Action<Company> change) { using var db = Db(); change(db.Companies.Single()); db.SaveChanges(); }

    [Fact]
    public void A_pc_with_its_own_data_always_backs_up()
    {
        Assert.True(BackupService.IsBackupPc);
        Assert.False(BackupService.ClaimIfUnassigned());
        BackupService.RunDailyBackupIfNeeded();
        Assert.Single(DataMaintenanceService.ListBackups());
    }

    [Fact]
    public void Shared_data_is_backed_up_only_by_the_chosen_pc()
    {
        Share();
        BackupService.RunDailyBackupIfNeeded();                    // nobody chosen yet
        Assert.Empty(DataMaintenanceService.ListBackups());
        Assert.True(BackupService.ClaimIfUnassigned());
        BackupService.RunDailyBackupIfNeeded();
        Assert.Single(DataMaintenanceService.ListBackups());
        using (var db = Db()) Assert.NotNull(db.Companies.Single().LastAutoBackupAt);

        SetCompany(c => c.BackupPc = "OTHER\\pc");
        File.Delete(Path.Combine(BackupService.BackupsFolder, "last-backup.txt"));
        Assert.False(BackupService.ClaimIfUnassigned());
        BackupService.RunDailyBackupIfNeeded();
        Assert.Single(DataMaintenanceService.ListBackups());
        Assert.Null(BackupService.StaleBackupWarning());
        Assert.Contains("OTHER\\pc", BackupService.StaleBackupWarning(DateTime.Now.AddDays(4)));
    }

    [Theory] [InlineData(1, false)] [InlineData(20, true)]
    public void Old_copies_on_other_pcs_age_out_only_while_the_backup_pc_is_working(int daysSinceBackup, bool kept)
    {
        Share();
        var old = Path.Combine(BackupService.BackupsFolder, "backup-2026-01-01_080000.zip");
        File.WriteAllText(old, "x"); File.SetCreationTime(old, DateTime.Now.AddDays(-40)); File.SetLastWriteTime(old, DateTime.Now.AddDays(-40));
        SetCompany(c => { c.BackupPc = "OTHER\\pc"; c.LastAutoBackupAt = DateTime.Now.AddDays(-daysSinceBackup); });
        BackupService.RunDailyBackupIfNeeded();
        Assert.Equal(kept, File.Exists(old));
    }

    [Fact]
    public void The_backup_before_an_upgrade_stays_in_the_shared_folder_until_the_backup_pc_collects_it()
    {
        Share();
        var path = BackupService.BackupNow("before-v9", BackupService.PreUpgradeFolder);
        Assert.StartsWith(AppDbContext.DataFolder, path);
        Assert.Contains(DataMaintenanceService.ListBackups(), b => b.Path == path);
        BackupService.UseThisPc();
        Assert.Equal(1, BackupService.MoveOldBackupsOutOfDataFolder());
        Assert.False(File.Exists(path));
        Assert.Contains(DataMaintenanceService.ListBackups(), b => b.Name.Contains("before-v9"));
    }

    // ---- Backup password ----
    [Fact]
    public void A_protected_backup_hides_the_data_and_restores_with_its_password()
    {
        using (var db = Db()) { db.Vendors.Add(new Vendor { Name = "Sub", TaxId = "900-11-2222" }); db.SaveChanges(); }
        var big = new byte[3_500_000]; new Random(1).NextBytes(big);
        File.WriteAllBytes(Path.Combine(AppDbContext.FilesFolder, "big.bin"), big);
        BackupService.SetPassword("shop password");
        var file = BackupService.BackupNow();
        Assert.EndsWith(".msmbackup", file);
        Assert.DoesNotContain("handypaperforces.db", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file)));
        Assert.Contains(DataMaintenanceService.ListBackups(), b => b.Path == file);

        BackupService.SetPassword("a newer password");              // so the saved key no longer fits this file
        Assert.Throws<BackupPasswordException>(() => DataMaintenanceService.RestoreBackup(file));
        Assert.Throws<BackupPasswordException>(() => DataMaintenanceService.RestoreBackup(file, "wrong password"));
        Assert.False(File.Exists(DataMaintenanceService.PendingRestorePath));
        using (var db = Db()) { db.Vendors.RemoveRange(db.Vendors); db.SaveChanges(); }
        File.Delete(Path.Combine(AppDbContext.FilesFolder, "big.bin"));
        RememberedSignInService.Remember(AddUser("Owner").Id);

        DataMaintenanceService.RestoreBackup(file, "shop password");
        SqliteConnection.ClearAllPools();
        Assert.Equal("Backup restored.", DataMaintenanceService.ApplyPendingRestore());
        using (var db = Db()) Assert.Equal("900-11-2222", db.Vendors.Single().TaxId);
        Assert.Equal(big, File.ReadAllBytes(Path.Combine(AppDbContext.FilesFolder, "big.bin")));
        Assert.Null(RememberedSignInService.Find());
        DataMaintenanceService.StageRestore(BackupService.BackupNow());   // the newer password is still in use, and needs no typing here
        Assert.EndsWith(".msmbackup", BackupService.BackupNow());
        BackupService.SetPassword(null);
        Assert.EndsWith(".zip", BackupService.BackupNow());
    }

    [Fact]
    public void A_changed_or_cut_off_protected_backup_is_refused()
    {
        BackupService.SetPassword("shop password");
        var data = new byte[2_500_000]; new Random(2).NextBytes(data);
        File.WriteAllBytes(Path.Combine(AppDbContext.FilesFolder, "f.bin"), data);
        var bytes = File.ReadAllBytes(BackupService.BackupNow());
        void Refused(byte[] b)
        {
            var p = Path.Combine(Root, "bad.msmbackup"); File.WriteAllBytes(p, b);
            Assert.ThrowsAny<Exception>(() => DataMaintenanceService.StageRestore(p));
            Assert.False(File.Exists(DataMaintenanceService.PendingRestorePath));
        }
        const int header = 36, frame = 20, block = 1 << 20;
        Refused(bytes[..(header + frame + block)]);                 // cut exactly after a block
        Refused(bytes[..^5]);
        Refused(bytes.Append((byte)0).ToArray());
        var flipped = (byte[])bytes.Clone(); flipped[^30] ^= 1; Refused(flipped);
        var first = bytes[header..(header + frame + block)]; var second = bytes[(header + frame + block)..(header + 2 * (frame + block))];
        Refused(bytes[..header].Concat(second).Concat(first).Concat(bytes[(header + 2 * (frame + block))..]).ToArray());
    }

    // ---- Roles ----
    private void SignInAs(string pages, bool manager = false)
    {
        using (var db = Db()) { db.AppRoles.Add(new AppRole { Name = "Limited", Pages = pages }); db.SaveChanges(); }
        CurrentSession.CurrentUser = AddUser("Shop", "Limited");
        CurrentSession.CurrentUser.IsManager = manager;
        PageAccess.Reset();
    }

    [Fact]
    public void Search_leaves_out_records_the_role_cannot_open()
    {
        using (var db = Db())
        {
            db.Employees.Add(new Employee { Name = "Pat Test" }); db.Vendors.Add(new Vendor { Name = "Pat Supply" });
            db.Projects.Add(new Project { Name = "Pat Job", Number = 5 }); db.SaveChanges();
        }
        AddDoc(DocType.Invoice, 1, "Pat"); AddDoc(DocType.Estimate, 2, "Pat");
        SignInAs("search,projects,estimates");
        Assert.Equal(new[] { "Estimate", "Project" }, SearchService.Find("Pat", PageAccess.CanOpenRecord).Select(h => h.Kind).Order().ToArray());
        CurrentSession.CurrentUser = AddUser("Owner"); PageAccess.Reset();
        Assert.Equal(5, SearchService.Find("Pat", PageAccess.CanOpenRecord).Count);
    }

    [Fact]
    public void Every_kind_the_search_finds_can_be_given_to_a_role()
    {
        SignInAs(string.Join(",", PageAccess.All.Select(p => p.Key)));
        foreach (var kind in new[] { "Client", "Vendor", "Invoice", "Estimate", "Work Order", "Project", "Purchase Order", "RFQ", "RFI", "Part", "House Part", "Employee", "Expense" })
            Assert.True(PageAccess.CanOpenRecord(kind), kind);
        Assert.False(PageAccess.CanOpenRecord("Something new"));    // an unlisted kind is closed, not open
    }

    [Fact]
    public void Standard_starts_without_pay_and_tax_ids()
    {
        CurrentSession.CurrentUser = AddUser("Shop", "Standard");
        PageAccess.Reset();
        foreach (var closed in new[] { "employees", "payrollruns", "report1099" }) Assert.False(PageAccess.CanOpen(closed), closed);
        Assert.False(PageAccess.CanSeeTaxIds);
        Assert.True(PageAccess.CanOpen("invoices"));
        Assert.True(PageAccess.CanSeeProjectMoney);
    }

    [Theory]
    [InlineData("projects,schedule,workorders,parts", false, false)]
    [InlineData("projects,estimates", true, false)]
    [InlineData("projects,invoices", true, false)]
    [InlineData("projects,jobprofit", true, true)]
    public void A_projects_price_and_money_follow_the_role(string pages, bool price, bool money)
    {
        SignInAs(pages);
        Assert.Equal(price, PageAccess.CanSeeProjectPrice);
        Assert.Equal(money, PageAccess.CanSeeProjectMoney);
    }

    [Theory]
    [InlineData("reports", "pl", false)]
    [InlineData("reports,payrollruns", "pl,pr,tp", false)]
    [InlineData("reports,report1099", "pl,sub", false)]
    [InlineData("reports,jobprofit", "pl", false)]
    [InlineData("reports", "pl", true)]
    [InlineData("reports,jobprofit", "pl,lab", true)]
    public void Reports_about_pay_contractors_and_labor_cost_follow_the_role(string pages, string open, bool manager)
    {
        SignInAs(pages, manager);
        var may = open.Split(',');
        Assert.True(PageAccess.CanSeeReport("pl"));
        foreach (var id in new[] { "pr", "sub", "lab", "tp" }) Assert.Equal(may.Contains(id), PageAccess.CanSeeReport(id));
        // The gated ids are real reports, so a renamed report can't slip past the check.
        var ids = ReportService.Build(DateTime.Today.Year).Select(r => r.Id).ToList();
        foreach (var id in new[] { "pr", "sub", "lab", "tp" }) Assert.Contains(id, ids);
    }

    [Fact]
    public void Documents_doesnt_open_invoices()
    {
        SignInAs("clients,estimates,documents,projects,timeclock");
        Assert.False(PageAccess.CanOpenRecord("Invoice"));
        Assert.False(PageAccess.CanSeeReceivables);
        Assert.False(PageAccess.CanCreateInvoices);
        Assert.True(PageAccess.CanOpenRecord("Estimate"));
        Assert.True(PageAccess.CanOpenRecord("Work Order"));
        Assert.True(PageAccess.CanCreateEstimates);
        Assert.False(PageAccess.CanOpenDocumentFolders);    // those folders hold invoice PDFs too
        Assert.False(PageAccess.CanSeeLaborCost);
    }

    [Theory]
    [InlineData("timeclock,employees,workorders,projects", false)]
    [InlineData("timeclock", true)]
    public void Only_managers_work_with_other_peoples_time(string pages, bool manager)
    {
        SignInAs(pages, manager);
        Assert.True(PageAccess.CanOpen("timeclock"));
        Assert.Equal(manager, PageAccess.CanManageTime);
        Assert.Equal(manager, PageAccess.CanOpenRecord("Time Clock Entry"));
    }

    [Fact]
    public void View_as_a_role_shows_it_without_manager()
    {
        using (var db = Db()) { db.AppRoles.Add(new AppRole { Name = "Limited", Pages = "timeclock" }); db.SaveChanges(); }
        var owner = AddUser("Owner"); owner.IsManager = true;
        CurrentSession.CurrentUser = owner; PageAccess.Reset();
        CurrentSession.SetViewAs("Limited");
        Assert.False(PageAccess.CanManageTime);
        CurrentSession.SetViewAs(null);
        Assert.True(PageAccess.CanManageTime);
    }

    [Fact]
    public void Upgrading_adds_the_manager_box_unticked_and_keeps_everything_else()
    {
        var steps = Db().Database.GetMigrations().ToList();
        var before = steps[steps.FindIndex(m => m.EndsWith("UserIsManager")) - 1];
        using var db = Db();
        db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().Migrate(before);
        db.Database.ExecuteSqlRaw("INSERT INTO Users (Username, PasswordHash, Role, Active, CreatedAt, FailedLogins) VALUES ('Pat', 'hash', 'Standard', 1, '2026-01-02 03:04:05', 2)");
        db.Database.Migrate();
        var u = db.Users.AsNoTracking().Single(x => x.Username == "Pat");
        Assert.False(u.IsManager);
        Assert.Equal(("hash", "Standard", true, 2, new DateTime(2026, 1, 2, 3, 4, 5)), (u.PasswordHash, u.Role, u.Active, u.FailedLogins, u.CreatedAt));
    }

    [Fact]
    public void Manager_box_works_in_the_list_and_the_edit_window_and_shows_ticked_for_an_admin()
    {
        var owner = AddUser("Owner"); var pat = AddUser("Pat", "Standard");
        User Now(int id) { using var db = Db(); return db.Users.AsNoTracking().Single(u => u.Id == id); }

        CurrentSession.CurrentUser = pat;
        Assert.NotNull(UserEditViewModel.SetManager(pat.Id, true));         // nobody makes themselves a manager
        CurrentSession.CurrentUser = owner;
        Assert.Null(UserEditViewModel.SetManager(pat.Id, true));
        Assert.True(Now(pat.Id).ShowsAsManager);

        var vm = new UserEditViewModel(Now(pat.Id));
        Assert.True(vm.CanSetManager); Assert.True(vm.ManagerTicked);
        vm.ManagerTicked = false; Assert.Null(vm.Save("", ""));
        Assert.False(Now(pat.Id).IsManager);
        vm = new UserEditViewModel(Now(pat.Id)) { ManagerTicked = true }; Assert.Null(vm.Save("", ""));
        Assert.True(Now(pat.Id).IsManager);

        // An Admin shows as ticked and fixed; picking another role frees the box again with the person's own setting.
        var admin = new UserEditViewModel(Now(owner.Id));
        Assert.True(admin.ManagerTicked); Assert.False(admin.CanSetManager); Assert.Contains("Admin", admin.ManagerHint);
        Assert.NotNull(UserEditViewModel.SetManager(owner.Id, true));
        Assert.True(Now(owner.Id).ShowsAsManager); Assert.False(Now(owner.Id).IsManager);
        admin.Role = "Standard";
        Assert.True(admin.CanSetManager); Assert.False(admin.ManagerTicked);
    }

    [Fact]
    public void Admin_always_manages_time_and_sees_payroll()
    {
        CurrentSession.CurrentUser = AddUser("Owner"); PageAccess.Reset();
        Assert.True(PageAccess.CanManageTime);
        Assert.True(PageAccess.CanSeePayroll);
    }

    [Fact]
    public void Standard_doesnt_manage_time_or_see_payroll_totals()
    {
        CurrentSession.CurrentUser = AddUser("Shop", "Standard"); PageAccess.Reset();
        Assert.False(PageAccess.CanManageTime);
        Assert.False(PageAccess.CanSeePayroll);
        Assert.True(PageAccess.CanOpen("financeoverview"));
    }

    [Fact]
    public void Profit_and_loss_without_payroll_gives_no_payroll_away()
    {
        using (var db = Db())
        {
            var run = new PayrollRun { RunDate = new DateTime(2026, 3, 6), PeriodStart = new DateTime(2026, 3, 1), PeriodEnd = new DateTime(2026, 3, 6) };
            run.Items.Add(new PayrollRunItem { Employee = new Employee { Name = "Pat" }, EmployeeName = "Pat", RegularHours = 10, HourlyRate = 77.77m });
            db.PayrollRuns.Add(run);
            db.Expenses.Add(new Expense { Date = new DateTime(2026, 3, 2), Amount = 100m, Category = "Fuel" });
            db.SaveChanges();
        }
        static ReportDef Pl(bool payroll) => ReportService.Build(2026, payroll).Single(r => r.Id == "pl");
        Assert.Contains("777.70", Pl(true).ToCsv());
        var csv = Pl(false).ToCsv();
        Assert.DoesNotContain("777.70", csv); Assert.DoesNotContain("877.70", csv);
        Assert.DoesNotContain("Payroll (gross)", csv);
        Assert.Equal(-100m, Pl(false).Totals()![4]);
    }

    [Fact]
    public void Document_folders_stay_closed_without_the_documents_page()
    {
        SignInAs("projects,workorders,timeclock,invoices");
        Assert.False(PageAccess.CanOpenDocumentFolders);
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void Upgrading_changes_the_standard_role_only_if_nobody_edited_it(bool edited)
    {
        var steps = Db().Database.GetMigrations().ToList();
        var before = steps[steps.FindIndex(m => m.EndsWith("SignInAndBackupSafety")) - 1];
        using var db = Db();
        db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().Migrate(before);
        var pages = edited ? "employees,clients" : string.Join(",", PageAccess.All.Select(p => p.Key));
        db.Database.ExecuteSqlRaw("UPDATE AppRoles SET Pages = {0} WHERE Name = 'Standard'", pages);
        db.Database.Migrate();
        var now = PageAccess.Split(db.AppRoles.AsNoTracking().Single(r => r.Name == "Standard").Pages);
        Assert.Equal(edited, now.Contains("employees"));
        Assert.Contains("clients", now);
    }
}
