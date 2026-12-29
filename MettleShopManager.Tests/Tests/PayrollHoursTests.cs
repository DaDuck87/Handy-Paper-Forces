using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Overtime is over 40 hours per workweek (the day it starts is a setting), not per pay period.</summary>
public class PayrollHoursTests : TestDb
{
    private static readonly DateTime Sun = new(2026, 11, 1);   // a Sunday

    private static TimeClockEntry Day(int day, decimal hours) => new() { ClockIn = Sun.AddDays(day).AddHours(8), ManualHours = hours };
    /// <summary>Monday to Friday of the week that starts <paramref name="week"/> weeks after Sun.</summary>
    private static IEnumerable<TimeClockEntry> Week(int week, decimal perDay) => Enumerable.Range(1, 5).Select(d => Day(week * 7 + d, perDay));
    private static (decimal, decimal) Split(IEnumerable<TimeClockEntry> t, int from, int to, DayOfWeek start = DayOfWeek.Sunday) => PayrollHours.Split(t, Sun.AddDays(from), Sun.AddDays(to), start);

    [Fact]
    public void Two_forty_hour_weeks_have_no_overtime() => Assert.Equal((80m, 0m), Split(Week(0, 8).Concat(Week(1, 8)), 0, 13));

    [Fact]
    public void A_short_week_doesnt_cancel_a_long_one() => Assert.Equal((70m, 10m), Split(Week(0, 10).Concat(Week(1, 6)), 0, 13));

    [Fact]
    public void One_week_run_is_as_before() => Assert.Equal((40m, 5m), Split(Week(0, 9), 0, 6));

    [Fact]
    public void Weeks_run_sunday_to_saturday()
    {
        Assert.Equal(Sun, PayrollHours.WeekOf(Sun.AddDays(6).AddHours(23), DayOfWeek.Sunday));
        Assert.Equal(Sun.AddDays(7), PayrollHours.WeekOf(Sun.AddDays(7), DayOfWeek.Sunday));
        // Saturday belongs to the week before it, Sunday to the week after.
        Assert.Equal((80m, 4m), Split(Week(0, 8).Concat(Week(1, 8)).Append(Day(6, 4)), 0, 13));
        Assert.Equal((44m, 0m), Split(Week(0, 8).Append(Day(7, 4)), 0, 13));
    }

    [Fact]
    public void A_week_split_between_two_periods_pays_each_hour_once()
    {
        var t = Week(0, 10).ToList();                            // 50 hours, Monday to Friday
        Assert.Equal((30m, 0m), Split(t, -10, 3));               // period ends Wednesday
        Assert.Equal((10m, 10m), Split(t, 4, 17));               // next one starts Thursday
        Assert.Equal((0m, 10m), Split(t, 5, 18));                // 40 already worked before the period
    }

    [Fact]
    public void The_pay_week_can_start_on_another_day()
    {
        Assert.Equal(Sun.AddDays(1), PayrollHours.WeekOf(Sun.AddDays(7), DayOfWeek.Monday));
        Assert.Equal("Monday through Sunday", PayrollHours.WeekText(DayOfWeek.Monday));
        Assert.Equal("Sunday through Saturday", PayrollHours.WeekText(DayOfWeek.Sunday));
        // Sunday the 8th: a new week when weeks start on Sunday, the end of the last one when they start on Monday.
        var t = Week(0, 8).Append(Day(7, 6)).ToList();
        Assert.Equal((46m, 0m), Split(t, 0, 13));
        Assert.Equal((40m, 6m), Split(t, 0, 13, DayOfWeek.Monday));
    }

    private static void SignIn(string role)
    {
        CurrentSession.CurrentUser = AddUser("pw-" + role, role); PageAccess.Reset();
    }

    [Fact]
    public void Admin_and_roles_with_payroll_runs_set_the_pay_week_and_others_cant()
    {
        using (var db = Db())
        {
            db.AppRoles.Add(new AppRole { Name = "Bookkeeper", Pages = "payrollruns" });
            db.AppRoles.Add(new AppRole { Name = "Production", Pages = "projects,timeclock,settings" });
            var run = new PayrollRun { PeriodStart = Sun, PeriodEnd = Sun.AddDays(13), RunDate = Sun.AddDays(14), Status = "Finalized" };
            run.Items.Add(new PayrollRunItem { Employee = new Employee { Name = "Pat" }, EmployeeName = "Pat", RegularHours = 40, OvertimeHours = 40 });
            db.PayrollRuns.Add(run); db.SaveChanges();
        }
        Assert.Equal(DayOfWeek.Sunday, PayrollHours.WeekStart());

        SignIn("Production");
        Assert.False(PayrollHours.SetWeekStart(DayOfWeek.Friday));
        Assert.Equal(DayOfWeek.Sunday, PayrollHours.WeekStart());

        SignIn("Bookkeeper");
        Assert.True(PayrollHours.SetWeekStart(DayOfWeek.Monday));
        Assert.Equal(DayOfWeek.Monday, PayrollHours.WeekStart());

        SignIn("Admin");
        Assert.True(PayrollHours.SetWeekStart(DayOfWeek.Wednesday));
        Assert.Equal(DayOfWeek.Wednesday, PayrollHours.WeekStart());
        Assert.False(PayrollHours.SetWeekStart((DayOfWeek)9));

        using var after = Db();
        var item = after.PayrollRuns.Include(r => r.Items).Single().Items.Single();
        Assert.Equal((40m, 40m), (item.RegularHours, item.OvertimeHours));   // saved runs stay
        Assert.Contains(after.ActivityLog.ToList(), a => a.Text == "Pay week changed to Monday through Sunday");
    }

    [Fact]
    public void Upgrading_starts_with_sunday_and_keeps_company_settings()
    {
        using var db = Db();
        db.Companies.Where(c => c.Id == 1).ExecuteDelete();
        db.Companies.Add(new Company { Id = 1, Name = "Shop" }); db.SaveChanges();
        var m = db.GetService<IMigrator>();
        m.Migrate("20261228161926_TimeChanges");
        m.Migrate();
        using var up = Db();
        var co = up.Companies.AsNoTracking().Single(c => c.Id == 1);
        Assert.Equal(("Shop", DayOfWeek.Sunday), (co.Name, co.PayWeekStart));
    }

    [Fact]
    public void Open_and_out_of_range_entries_are_ignored()
    {
        var open = new TimeClockEntry { ClockIn = Sun.AddDays(2) };
        var clocked = new TimeClockEntry { ClockIn = Sun.AddDays(6).AddHours(20), ClockOut = Sun.AddDays(7).AddHours(4) };   // counts on Saturday
        Assert.Equal((40m, 8m), Split(Week(0, 8).Append(open).Append(clocked).Append(Day(-1, 9)).Append(Day(14, 9)), 0, 13));
    }
}
