using System;

namespace HandyPaperForces.Models;

public class TimeClockEntry
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime ClockIn { get; set; } = DateTime.Now;
    public DateTime? ClockOut { get; set; }
    public string Notes { get; set; } = "";

    public decimal Hours => ClockOut is DateTime co ? (decimal)(co - ClockIn).TotalHours : 0;
    public bool IsOpen => ClockOut == null;
}
