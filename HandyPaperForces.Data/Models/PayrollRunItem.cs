namespace HandyPaperForces.Models;

public class PayrollRunItem
{
    public int Id { get; set; }

    public int PayrollRunId { get; set; }
    public PayrollRun? PayrollRun { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    // Snapshot so later rate changes don't rewrite the history of a finalized run.
    public string EmployeeName { get; set; } = "";
    public decimal HourlyRate { get; set; }

    public decimal RegularHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal MileageReimbursement { get; set; }

    // Simplification: overtime is whatever's over 40 hours for the whole pay period, not
    // computed per individual week -- fine for a one- or two-week period, which covers the
    // common cases (weekly/biweekly payroll).
    public decimal FlatPay { get; set; }                 // salary for the period (salaried employees)
    public decimal WithholdingPct { get; set; }          // withholding / deductions you enter (not calculated)

    public decimal GrossPay => RegularHours * HourlyRate + OvertimeHours * HourlyRate * 1.5m + FlatPay + MileageReimbursement;
    public decimal Withheld => System.Math.Round(GrossPay * WithholdingPct / 100m, 2, System.MidpointRounding.AwayFromZero);
    public decimal NetPay => GrossPay - Withheld;
}
