using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Employee clocks wrong, a manager fixes it, the financial team approves, and only then the hours change.</summary>
public class TimeApprovalTests : TestDb
{
    private static readonly DateTime Day = DateTime.Today.AddDays(-3);
    private readonly User _manager, _finance;
    private readonly int _pat, _entry;

    public TimeApprovalTests()
    {
        using (var db = Db())
        {
            db.AppRoles.Add(new AppRole { Name = "Bookkeeper", Pages = "payrollruns,timeapprovals" });
            var e = new Employee { Name = "Pat", HourlyRate = 20 };
            db.Employees.Add(e); db.SaveChanges(); _pat = e.Id;
            var t = new TimeClockEntry { EmployeeId = _pat, ClockIn = Day.AddHours(8).AddMilliseconds(345), ClockOut = Day.AddHours(20), Notes = "n" };
            db.TimeClockEntries.Add(t); db.SaveChanges(); _entry = t.Id;
        }
        _manager = AddUser("Morgan", "Standard");
        using (var db = Db()) { db.Users.Find(_manager.Id)!.IsManager = true; db.SaveChanges(); }
        _manager.IsManager = true;
        _finance = AddUser("Fran", "Bookkeeper");
        As(_manager);
    }

    private static void As(User u) { CurrentSession.CurrentUser = u; AppDbContext.CurrentUserName = u.Username; PageAccess.Reset(); }
    private TimeValues Fixed(int outHour = 17, string notes = "n") => new(_pat, Day.AddHours(8), Day.AddHours(outHour), null, null, null, notes);
    private static TimeClockEntry? Entry(int id) { using var db = Db(); return db.TimeClockEntries.AsNoTracking().FirstOrDefault(t => t.Id == id); }
    private static List<TimeChange> Changes() { using var db = Db(); return db.TimeChanges.AsNoTracking().OrderBy(c => c.Id).ToList(); }
    private static decimal Total() { using var db = Db(); return Math.Round(db.TimeClockEntries.ToList().Sum(t => t.Hours), 2); }

    [Fact]
    public void An_edit_changes_nothing_until_the_financial_team_approves()
    {
        Assert.Null(TimeChangeService.RequestEdit(_entry, Fixed(), "forgot to clock out", out var sent));
        Assert.True(sent);
        Assert.Equal(12m, Total());
        var c = Assert.Single(Changes());
        Assert.Equal(("Pending", "Morgan", "forgot to clock out", "-3.00"), (c.Status, c.RequestedBy, c.Reason, c.HoursChange));

        Assert.NotNull(TimeChangeService.Approve(c.Id));   // the manager isn't on the financial team
        Assert.Equal(12m, Total());

        As(_finance);
        Assert.Null(TimeChangeService.Approve(c.Id));
        Assert.Equal(9m, Total());
        c = Assert.Single(Changes());
        Assert.Equal(("Approved", "Fran"), (c.Status, c.DecidedBy)); Assert.NotNull(c.DecidedAt);
        Assert.NotNull(TimeChangeService.Approve(c.Id));   // once only
        using var db = Db();
        Assert.Contains(db.ActivityLog.ToList(), a => a.User == "Fran" && a.Text.Contains("Pat") && a.Text.Contains("Pending -> Approved"));
    }

    [Fact]
    public void Added_and_deleted_time_wait_too()
    {
        Assert.Null(TimeChangeService.RequestAdd(new TimeValues(_pat, Day.AddHours(8), Day.AddHours(8), 2.5m, null, null, "")));
        Assert.Null(TimeChangeService.RequestDelete(_entry, "double"));
        Assert.Equal(12m, Total());
        As(_finance);
        foreach (var c in Changes()) Assert.Null(TimeChangeService.Approve(c.Id));
        Assert.Equal(2.5m, Total());
        Assert.Null(Entry(_entry));
        Assert.NotNull(Entry(Changes()[0].EntryId!.Value));
    }

    [Fact]
    public void A_rejected_or_cancelled_change_leaves_the_time_alone()
    {
        TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        As(_finance);
        Assert.NotNull(TimeChangeService.Reject(Changes()[0].Id, " "));   // says why
        Assert.Null(TimeChangeService.Reject(Changes()[0].Id, "Pat left at 8 PM"));
        Assert.Equal(("Rejected", "Pat left at 8 PM"), (Changes()[0].Status, Changes()[0].RejectedWhy));
        As(_manager);
        TimeChangeService.RequestDelete(_entry);
        Assert.Null(TimeChangeService.Cancel(Changes()[1].Id));
        Assert.Equal(12m, Total());
        Assert.Equal(0, TimeChangeService.WaitingCount());
    }

    [Fact]
    public void Nobody_approves_their_own_change_unless_nobody_else_can()
    {
        var owner = AddUser("Owner");
        As(owner);
        TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        var id = Changes()[0].Id;
        Assert.NotNull(TimeChangeService.Approve(id));
        Assert.Equal(12m, Total());
        using (var db = Db()) { db.Users.Find(_finance.Id)!.Active = false; db.SaveChanges(); }
        Assert.Null(TimeChangeService.Approve(id));   // a one-person office isn't stuck
        Assert.Equal(9m, Total());
        Assert.Contains("Own change", Changes()[0].DecisionNote);
    }

    [Fact]
    public void Only_managers_ask_and_a_removed_role_or_user_cant_approve()
    {
        As(_finance);
        Assert.NotNull(TimeChangeService.RequestEdit(_entry, Fixed(), "", out _));
        Assert.NotNull(TimeChangeService.RequestDelete(_entry));
        As(_manager); TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        As(_finance);
        using (var db = Db()) { db.Users.Find(_finance.Id)!.Role = "Standard"; db.SaveChanges(); }   // changed while still signed in
        Assert.NotNull(TimeChangeService.Approve(Changes()[0].Id));
        Assert.NotNull(TimeChangeService.Reject(Changes()[0].Id, "x"));
    }

    [Fact]
    public void Only_a_note_saves_right_away_and_a_newer_change_replaces_the_waiting_one()
    {
        // The window shows times without the fraction of a second the clock recorded.
        Assert.Null(TimeChangeService.RequestEdit(_entry, new TimeValues(_pat, Day.AddHours(8), Day.AddHours(20), null, null, null, "new note"), "", out var sent));
        Assert.False(sent); Assert.Equal("new note", Entry(_entry)!.Notes); Assert.Empty(Changes());

        TimeChangeService.RequestEdit(_entry, Fixed(17, "new note"), "", out _);
        TimeChangeService.RequestEdit(_entry, Fixed(16, "new note"), "", out _);
        Assert.Equal(new[] { "Replaced", "Pending" }, Changes().Select(c => c.Status));
        As(_finance);
        Assert.NotNull(TimeChangeService.Approve(Changes()[0].Id));
        Assert.Null(TimeChangeService.Approve(Changes()[1].Id));
        Assert.Equal(8m, Total());
    }

    [Fact]
    public void A_change_made_against_older_times_isnt_applied()
    {
        TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        using (var db = Db()) { db.TimeClockEntries.Find(_entry)!.ClockOut = Day.AddHours(19); db.SaveChanges(); }
        As(_finance);
        Assert.Contains("no longer", TimeChangeService.Approve(Changes()[0].Id));
        Assert.Equal(11m, Total());
    }

    [Fact]
    public void Someone_who_forgot_to_clock_out_can_clock_in_while_the_fix_waits()
    {
        using (var db = Db()) { db.TimeClockEntries.Find(_entry)!.ClockOut = null; db.SaveChanges(); }
        using (var db = Db()) Assert.Single(TimeChangeService.ClockedIn(db));
        TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        using (var db = Db()) Assert.Empty(TimeChangeService.ClockedIn(db));
        As(_finance);
        TimeChangeService.Reject(Changes()[0].Id, "no");
        using (var db = Db()) Assert.Single(TimeChangeService.ClockedIn(db));
    }

    [Fact]
    public void Payroll_hears_about_waiting_changes_and_the_approver_about_finalized_payroll()
    {
        TimeChangeService.RequestEdit(_entry, Fixed(), "", out _);
        using var db = Db();
        Assert.Equal(1, TimeChangeService.WaitingIn(db, Day, Day));
        Assert.Equal(0, TimeChangeService.WaitingIn(db, Day.AddDays(1), Day.AddDays(2)));
        Assert.Equal("", TimeChangeService.Warnings(db, Changes()[0]));
        db.PayrollRuns.Add(new PayrollRun { PeriodStart = Day.AddDays(-1), PeriodEnd = Day.AddDays(1), RunDate = Day, Status = "Finalized" }); db.SaveChanges();
        Assert.Contains("finalized", TimeChangeService.Warnings(db, Changes()[0]));
    }

    [Fact]
    public void Upgrading_keeps_recorded_time_and_gives_the_page_to_roles_that_run_payroll()
    {
        var steps = Db().Database.GetMigrations().ToList();
        using var db = Db();
        db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().Migrate(steps[steps.FindIndex(m => m.EndsWith("_TimeChanges")) - 1]);
        db.Database.ExecuteSqlRaw("UPDATE AppRoles SET Pages = 'clients,payrollruns' WHERE Name = 'Bookkeeper'");
        db.Database.Migrate();
        HashSet<string> Pages(string role) => PageAccess.Split(db.AppRoles.AsNoTracking().Single(r => r.Name == role).Pages);
        Assert.Equal(new[] { "clients", "payrollruns", "timeapprovals" }, Pages("Bookkeeper").Order());
        Assert.DoesNotContain("timeapprovals", Pages("Standard"));
        Assert.Equal(12m, Total());
    }
}
