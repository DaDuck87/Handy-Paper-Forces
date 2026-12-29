using System;

namespace MettleShopManager.Models;

/// <summary>A change to someone's recorded time (added, edited or deleted by a manager) that waits for the financial
/// team. The time clock entry itself stays as it was until the change is approved. Kept afterwards as the record of
/// who changed what and who approved it, so names and jobs are stored as text and nothing here is a foreign key.</summary>
public class TimeChange
{
    public const string Add = "Add", Edit = "Edit", Delete = "Delete";
    public const string Pending = "Pending", Approved = "Approved", Rejected = "Rejected", Cancelled = "Cancelled", Replaced = "Replaced";

    public int Id { get; set; }
    public string Kind { get; set; } = Edit;
    public string Status { get; set; } = Pending;

    /// <summary>The entry being changed. For added time, the entry made when it was approved.</summary>
    public int? EntryId { get; set; }

    // The entry as it was (empty for added time).
    public int? OldEmployeeId { get; set; }
    public string OldEmployee { get; set; } = "";
    public DateTime? OldClockIn { get; set; }
    public DateTime? OldClockOut { get; set; }
    public decimal? OldManualHours { get; set; }
    public int? OldWorkOrderId { get; set; }
    public int? OldProjectId { get; set; }
    public string OldJob { get; set; } = "";
    public string OldNotes { get; set; } = "";

    // The entry as asked for (empty for deleted time).
    public int? NewEmployeeId { get; set; }
    public string NewEmployee { get; set; } = "";
    public DateTime? NewClockIn { get; set; }
    public DateTime? NewClockOut { get; set; }
    public decimal? NewManualHours { get; set; }
    public int? NewWorkOrderId { get; set; }
    public int? NewProjectId { get; set; }
    public string NewJob { get; set; } = "";
    public string NewNotes { get; set; } = "";

    public string Reason { get; set; } = "";
    public int RequestedByUserId { get; set; }
    public string RequestedBy { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.Now;

    public int? DecidedByUserId { get; set; }
    public string DecidedBy { get; set; } = "";
    public DateTime? DecidedAt { get; set; }
    public string DecisionNote { get; set; } = "";

    // ---- How it reads on screen and in the activity log ----
    public string Employee => Kind == Add || OldEmployee == NewEmployee || NewEmployee == "" ? (OldEmployee == "" ? NewEmployee : OldEmployee) : $"{OldEmployee} to {NewEmployee}";
    public DateTime WorkDate => (OldClockIn ?? NewClockIn ?? RequestedAt).Date;
    public decimal OldHours => HoursOf(OldClockIn, OldClockOut, OldManualHours);
    public decimal NewHours => HoursOf(NewClockIn, NewClockOut, NewManualHours);
    public string HoursChange
    {
        get
        {
            var d = Math.Round(NewHours - OldHours, 2, MidpointRounding.AwayFromZero);
            return d == 0 ? "0.00" : d.ToString("+0.00;-0.00");
        }
    }
    private bool JobChanged => Kind == Edit && OldJob != NewJob;
    public string Before => Kind == Add ? "(nothing recorded)" : Text(OldClockIn, OldClockOut, OldManualHours) + (JobChanged || Kind == Delete ? $" · {OldJob}" : "");
    public string After => Kind == Delete ? "(deleted)" : Text(NewClockIn, NewClockOut, NewManualHours) + (JobChanged || Kind == Add ? $" · {NewJob}" : "");
    public string StatusText => Status switch
    {
        Pending => "Waiting for approval",
        Approved => $"Approved by {DecidedBy}",
        Rejected => $"Rejected by {DecidedBy}",
        Cancelled => $"Cancelled by {DecidedBy}",
        Replaced => "Replaced by a newer change",
        _ => Status,
    };

    public string RejectedWhy => Status == Rejected ? DecisionNote : "";

    private static decimal HoursOf(DateTime? start, DateTime? end, decimal? manual) =>
        manual ?? (start is DateTime s && end is DateTime e ? (decimal)(e - s).TotalHours : 0);

    private static string Text(DateTime? start, DateTime? end, decimal? manual)
    {
        if (start is not DateTime s) return "";
        if (manual is decimal m) return $"{s:d}, {m:0.00} h by hand";
        if (end is not DateTime e) return $"{s:d} {s:t}, still clocked in";
        return $"{s:d} {s:t} to {(e.Date == s.Date ? e.ToString("t") : e.ToString("g"))} ({(e - s).TotalHours:0.00} h)";
    }
}
