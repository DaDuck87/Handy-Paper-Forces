using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>What a time clock entry should say.</summary>
public record TimeValues(int EmployeeId, DateTime ClockIn, DateTime? ClockOut, decimal? ManualHours, int? WorkOrderId, int? ProjectId, string Notes);

/// <summary>
/// Changes to recorded time wait for the financial team: a manager's added, edited or deleted time is stored as a
/// <see cref="TimeChange"/>, and the time clock entry (so payroll and job costs too) changes only when someone with the
/// Time Approvals page approves it. Clocking in and out isn't a change and needs no approval.
/// Methods return what went wrong, or null.
/// </summary>
public static class TimeChangeService
{
    public const string SentText = "Sent to the financial team for approval. The hours stay as they were until it's approved.";
    public const string DeletePrompt = "Why should this time entry be deleted? The financial team sees this, and the entry stays until they approve. (Optional)";
    private const string NotManager = "Only managers and Admin can change recorded time.";
    private const string EntryGone = "That time entry is no longer there.";

    // ---- Asking for a change (managers) ----

    public static string? RequestAdd(TimeValues v, string reason = "")
    {
        if (Asker() is not User me) return NotManager;
        using var db = new AppDbContext();
        var c = New(me, TimeChange.Add, reason);
        SetNew(db, c, v);
        db.TimeChanges.Add(c);
        db.SaveChanges();
        return null;
    }

    /// <summary><paramref name="sent"/> is false when nothing needs approval: only the note changed (saved right away),
    /// or the entry was put back to what's recorded (a waiting change is then cancelled).</summary>
    public static string? RequestEdit(int entryId, TimeValues v, string reason, out bool sent)
    {
        sent = false;
        if (Asker() is not User me) return NotManager;
        using var db = new AppDbContext();
        using var tx = db.Database.BeginTransaction();
        var e = db.TimeClockEntries.Find(entryId);
        if (e == null) return EntryGone;
        bool same = e.EmployeeId == v.EmployeeId && SameMoment(e.ClockIn, v.ClockIn) && SameMoment(e.ClockOut, v.ClockOut)
                    && e.ManualHours == v.ManualHours && e.WorkOrderId == v.WorkOrderId && e.ProjectId == v.ProjectId;
        CloseWaiting(db, entryId, me, same ? TimeChange.Cancelled : TimeChange.Replaced);
        if (same) e.Notes = v.Notes;
        else
        {
            var c = New(me, TimeChange.Edit, reason);
            SetOld(db, c, e);
            SetNew(db, c, v);
            db.TimeChanges.Add(c);
            sent = true;
        }
        db.SaveChanges();
        tx.Commit();
        return null;
    }

    public static string? RequestDelete(int entryId, string reason = "")
    {
        if (Asker() is not User me) return NotManager;
        using var db = new AppDbContext();
        using var tx = db.Database.BeginTransaction();
        var e = db.TimeClockEntries.Find(entryId);
        if (e == null) return EntryGone;
        CloseWaiting(db, entryId, me, TimeChange.Replaced);
        var c = New(me, TimeChange.Delete, reason);
        SetOld(db, c, e);
        db.TimeChanges.Add(c);
        db.SaveChanges();
        tx.Commit();
        return null;
    }

    /// <summary>A manager takes a waiting change back.</summary>
    public static string? Cancel(int changeId)
    {
        if (Asker() is not User me) return NotManager;
        using var db = new AppDbContext();
        using var tx = db.Database.BeginTransaction();
        var c = db.TimeChanges.Find(changeId);
        if (c == null || c.Status != TimeChange.Pending) return "That change is no longer waiting.";
        Decide(c, me, TimeChange.Cancelled, "");
        db.SaveChanges();
        tx.Commit();
        return null;
    }

    // ---- Deciding (financial team) ----

    /// <summary>Makes the change. Nobody approves their own, unless no one else could.</summary>
    public static string? Approve(int changeId)
    {
        using var db = new AppDbContext();
        using var tx = db.Database.BeginTransaction();   // takes the write lock, so two people can't approve the same change
        if (Approver(db) is not User me) return NotApprover;
        var c = db.TimeChanges.Find(changeId);
        if (c == null || c.Status != TimeChange.Pending) return "That change is no longer waiting.";
        bool own = c.RequestedByUserId == me.Id;
        if (own && OtherApproverExists(db, me.Id)) return "You made this change yourself, so someone else on the financial team has to approve it.";

        TimeClockEntry? e = null;
        if (c.Kind != TimeChange.Add)
        {
            e = c.EntryId is int id ? db.TimeClockEntries.Find(id) : null;
            if (e == null || !MatchesOld(c, e))
                return "The recorded time is no longer what it was when this change was made. Reject it, and have the manager make the change again.";
        }
        if (c.Kind == TimeChange.Delete) db.TimeClockEntries.Remove(e!);
        else
        {
            if (!db.Employees.Any(x => x.Id == c.NewEmployeeId)) return "That employee is no longer in the program. Reject this change.";
            if ((c.NewWorkOrderId is int w && !db.WorkOrders.Any(x => x.Id == w)) || (c.NewProjectId is int p && !db.Projects.Any(x => x.Id == p)))
                return "That job is no longer in the program. Reject this change, and have the manager pick another job.";
            if (e == null) db.TimeClockEntries.Add(e = new TimeClockEntry());
            e.EmployeeId = c.NewEmployeeId!.Value;
            e.ClockIn = c.NewClockIn!.Value;
            e.ClockOut = c.NewClockOut;
            e.ManualHours = c.NewManualHours;
            e.WorkOrderId = c.NewWorkOrderId;
            e.ProjectId = c.NewProjectId;
            if (c.Kind == TimeChange.Add || c.NewNotes != c.OldNotes) e.Notes = c.NewNotes;
        }
        Decide(c, me, TimeChange.Approved, own ? "Own change: no one else could approve it." : "");
        db.SaveChanges();
        if (c.Kind == TimeChange.Add) { c.EntryId = e!.Id; db.SuppressTracking = true; db.SaveChanges(); }
        tx.Commit();
        return null;
    }

    public static string? Reject(int changeId, string why)
    {
        if (string.IsNullOrWhiteSpace(why)) return "Say why, so the manager knows what to fix.";
        using var db = new AppDbContext();
        using var tx = db.Database.BeginTransaction();
        if (Approver(db) is not User me) return NotApprover;
        var c = db.TimeChanges.Find(changeId);
        if (c == null || c.Status != TimeChange.Pending) return "That change is no longer waiting.";
        Decide(c, me, TimeChange.Rejected, why.Trim());
        db.SaveChanges();
        tx.Commit();
        return null;
    }

    private const string NotApprover = "Only roles with the Time Approvals page can do this. An Admin can add it under Team > Roles.";

    // ---- Looking ----

    public static List<TimeChange> Waiting(AppDbContext db) =>
        db.TimeChanges.Where(c => c.Status == TimeChange.Pending).OrderBy(c => c.RequestedAt).ToList();

    public static int WaitingCount()
    {
        using var db = new AppDbContext();
        return db.TimeChanges.Count(c => c.Status == TimeChange.Pending);
    }

    /// <summary>Waiting changes that would touch hours in these days (payroll warns about them).</summary>
    public static int WaitingIn(AppDbContext db, DateTime from, DateTime to)
    {
        bool In(DateTime? d) => d is DateTime x && x.Date >= from.Date && x.Date <= to.Date;
        return Waiting(db).Count(c => In(c.OldClockIn) || In(c.NewClockIn));
    }

    /// <summary>What the person approving should know: times that look wrong, and payroll already finalized for those days.</summary>
    public static string Warnings(AppDbContext db, TimeChange c)
    {
        var list = new List<string>();
        if (c.Kind != TimeChange.Delete && c.NewEmployeeId is int emp && c.NewClockIn is DateTime start)
            list.AddRange(TimeClockCheck.Problems(db, emp, start, c.NewClockOut, c.NewManualHours, c.EntryId ?? 0));
        var final = db.PayrollRuns.Where(r => r.Status == "Finalized").Select(r => new { r.PeriodStart, r.PeriodEnd }).ToList();
        foreach (var r in final.Where(r => new[] { c.OldClockIn, c.NewClockIn }.Any(d => d is DateTime x && x.Date >= r.PeriodStart.Date && x.Date <= r.PeriodEnd.Date)))
            list.Add($"Payroll for {r.PeriodStart:d} to {r.PeriodEnd:d} is already finalized and won't change by itself.");
        return string.Join(" ", list);
    }

    /// <summary>People clocked in now. An entry with a waiting change that clocks it out (or deletes it) doesn't count, so
    /// someone who forgot to clock out can clock in again without waiting for the approval.</summary>
    public static IQueryable<TimeClockEntry> ClockedIn(AppDbContext db) =>
        db.TimeClockEntries.Where(t => t.ClockOut == null && t.ManualHours == null
            && !db.TimeChanges.Any(c => c.EntryId == t.Id && c.Status == TimeChange.Pending
                && (c.Kind == TimeChange.Delete || c.NewClockOut != null || c.NewManualHours != null)));

    // ---- Helpers ----

    private static User? Asker() => PageAccess.CanManageTime ? CurrentSession.CurrentUser : null;

    /// <summary>The signed-in person, if they may approve: checked against the database, not just the sign-in.</summary>
    private static User? Approver(AppDbContext db)
    {
        if (!PageAccess.CanApproveTime || CurrentSession.CurrentUser is not User me) return null;
        var row = db.Users.Where(u => u.Id == me.Id && u.Active).Select(u => u.Role).FirstOrDefault();
        return row != null && ApproverRoles(db).Contains(row) ? me : null;
    }

    private static HashSet<string> ApproverRoles(AppDbContext db)
    {
        var roles = db.AppRoles.ToList().Where(r => PageAccess.Split(r.Pages).Contains("timeapprovals")).Select(r => r.Name).ToHashSet();
        roles.Add(PageAccess.AdminRole);
        return roles;
    }

    private static bool OtherApproverExists(AppDbContext db, int me)
    {
        var roles = ApproverRoles(db);
        return db.Users.Where(u => u.Active && u.Id != me).Select(u => u.Role).ToList().Any(roles.Contains);
    }

    private static TimeChange New(User me, string kind, string reason) =>
        new() { Kind = kind, Reason = reason.Trim(), RequestedByUserId = me.Id, RequestedBy = me.Username, RequestedAt = DateTime.Now };

    private static void Decide(TimeChange c, User me, string status, string note)
    {
        c.Status = status; c.DecisionNote = note;
        c.DecidedByUserId = me.Id; c.DecidedBy = me.Username; c.DecidedAt = DateTime.Now;
    }

    private static void CloseWaiting(AppDbContext db, int entryId, User me, string status)
    {
        foreach (var c in db.TimeChanges.Where(c => c.EntryId == entryId && c.Status == TimeChange.Pending).ToList()) Decide(c, me, status, "");
    }

    private static void SetOld(AppDbContext db, TimeChange c, TimeClockEntry e)
    {
        c.EntryId = e.Id; c.OldEmployeeId = e.EmployeeId; c.OldEmployee = NameOf(db, e.EmployeeId);
        c.OldClockIn = e.ClockIn; c.OldClockOut = e.ClockOut; c.OldManualHours = e.ManualHours;
        c.OldWorkOrderId = e.WorkOrderId; c.OldProjectId = e.ProjectId; c.OldJob = JobOf(db, e.WorkOrderId, e.ProjectId); c.OldNotes = e.Notes;
    }

    private static void SetNew(AppDbContext db, TimeChange c, TimeValues v)
    {
        c.NewEmployeeId = v.EmployeeId; c.NewEmployee = NameOf(db, v.EmployeeId);
        c.NewClockIn = v.ClockIn; c.NewClockOut = v.ClockOut; c.NewManualHours = v.ManualHours;
        c.NewWorkOrderId = v.WorkOrderId; c.NewProjectId = v.ProjectId; c.NewJob = JobOf(db, v.WorkOrderId, v.ProjectId); c.NewNotes = v.Notes;
    }

    private static string NameOf(AppDbContext db, int employeeId) => db.Employees.Find(employeeId)?.Name ?? "Removed employee";

    private static string JobOf(AppDbContext db, int? workOrderId, int? projectId)
    {
        if (workOrderId is int w && db.WorkOrders.Find(w) is WorkOrder wo) return $"WO:{wo.Number}" + (string.IsNullOrWhiteSpace(wo.Job) ? "" : $" {wo.Job}");
        if (projectId is int p && db.Projects.Find(p) is Project pr) return pr.Name;
        return "No job";
    }

    private static bool MatchesOld(TimeChange c, TimeClockEntry e) =>
        e.EmployeeId == c.OldEmployeeId && SameMoment(e.ClockIn, c.OldClockIn) && SameMoment(e.ClockOut, c.OldClockOut)
        && e.ManualHours == c.OldManualHours && e.WorkOrderId == c.OldWorkOrderId && e.ProjectId == c.OldProjectId;

    /// <summary>Same to the second: the edit window shows times without fractions of a second.</summary>
    private static bool SameMoment(DateTime? a, DateTime? b) =>
        a == null || b == null ? a == b : a.Value.Ticks / TimeSpan.TicksPerSecond == b.Value.Ticks / TimeSpan.TicksPerSecond;
}
