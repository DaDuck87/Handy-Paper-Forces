using System;

namespace MettleShopManager.Models;

public class TimeClockEntry
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime ClockIn { get; set; } = DateTime.Now;
    public DateTime? ClockOut { get; set; }
    public string Notes { get; set; } = "";

    // Job the time is charged to (for job costing): a work order or a project.
    public int? WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    // Hours typed in by hand ("Add hours manually" / "Add time"), instead of clock in/out.
    public decimal? ManualHours { get; set; }

    public decimal Hours => ManualHours ?? (ClockOut is DateTime co ? (decimal)(co - ClockIn).TotalHours : 0);
    public bool IsOpen => ClockOut == null && ManualHours == null;
}
