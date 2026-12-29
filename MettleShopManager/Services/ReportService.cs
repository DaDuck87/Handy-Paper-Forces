using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Services;

public class ReportDef
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; set; } = "";
    public string[] Head { get; set; } = Array.Empty<string>();
    public List<object?[]> Rows { get; set; } = new();
    public int[] MoneyCols { get; set; } = Array.Empty<int>();
    public int[] SumCols { get; set; } = Array.Empty<int>();

    public object?[]? Totals()
    {
        if (SumCols.Length == 0 || Rows.Count == 0) return null;
        var t = new object?[Head.Length];
        t[0] = "Total";
        foreach (var i in SumCols) t[i] = Rows.Sum(r => r[i] is decimal d ? d : 0m);
        return t;
    }

    public string Display(object? v, int col) => v switch
    {
        null => "",
        decimal d when MoneyCols.Contains(col) => d.ToString("C"),
        decimal d => d.ToString("0.##"),
        DateTime dt => dt.ToString("MM/dd/yyyy"),
        _ => v.ToString() ?? "",
    };

    public DataTable ToTable()
    {
        var dt = new DataTable();
        // Safe column names (headers like "Payroll (gross)" break WPF binding paths); the grid shows Head[i].
        for (int i = 0; i < Head.Length; i++) dt.Columns.Add("c" + i, typeof(string));
        foreach (var r in Rows) dt.Rows.Add(r.Select((v, i) => (object)Display(v, i)).ToArray());
        var t = Totals();
        if (t != null) dt.Rows.Add(t.Select((v, i) => (object)Display(v, i)).ToArray());
        return dt;
    }

    public string ToCsv()
    {
        static string Q(string s) => s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        string Raw(object? v, int i) => v switch
        {
            null => "",
            decimal d => d.ToString(MoneyCols.Contains(i) ? "0.00" : "0.##", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("yyyy-MM-dd"),
            _ => v.ToString() ?? "",
        };
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Head.Select(Q)));
        foreach (var r in Rows) sb.AppendLine(string.Join(",", r.Select((v, i) => Q(Raw(v, i)))));
        var t = Totals();
        if (t != null) sb.AppendLine(string.Join(",", t.Select((v, i) => Q(Raw(v, i)))));
        return sb.ToString();
    }
}

/// <summary>The original app's Reports tab: 10 yearly reports, each viewable and exportable as CSV.</summary>
public static class ReportService
{
    /// <summary>With payroll false, Profit &amp; Loss leaves payroll out and shows net cash before payroll.</summary>
    public static List<ReportDef> Build(int year, bool payroll = true)
    {
        var f = FinanceData.Load();
        using var db = new AppDbContext();
        var co = f.Company;
        bool InY(DateTime d) => d.Year == year;

        var months = Enumerable.Range(1, 12).Select(m => new
        {
            Label = new DateTime(year, m, 1).ToString("MMM"),
            Issued = f.Invoiced(year, m), Paid = f.PaymentsReceived(year, m), Spent = f.ExpensesIn(year, m),
            Pay = f.Payroll(year, m), Tax = f.TaxInvoiced(year, m), TaxPaid = f.TaxCollected(year, m),
        }).Select(x => new { x.Label, x.Issued, x.Paid, x.Spent, x.Pay, Net = x.Paid - x.Spent - x.Pay, x.Tax, x.TaxPaid }).ToList();

        var invs = f.Invoices.Where(d => InY(d.Date)).OrderBy(d => d.Date).ThenBy(d => d.Number).ToList();
        var pays = f.Invoices.SelectMany(d => d.Payments.Select(p => (p, d))).Where(x => InY(x.p.Date)).OrderBy(x => x.p.Date).ToList();
        var exs = f.Expenses.Where(e => InY(e.Date)).OrderBy(e => e.Date).ToList();
        var invNum = f.Invoices.ToDictionary(d => d.Id, d => d.Number);
        var miles = f.Mileage.Where(m => InY(m.Date)).OrderBy(m => m.Date).ToList();
        var runs = f.PayrollRuns.Where(r => InY(r.RunDate)).OrderBy(r => r.RunDate).ToList();
        var thr = year >= 2026 ? 2000m : 600m;
        var vendors1099 = db.Vendors.Where(v => v.Is1099Subcontractor).Select(v => v.Id).ToHashSet();
        var subs = exs.Where(e => e.Category is "Subcontractors" or "Subcontractor" || (e.VendorId is int vid && vendors1099.Contains(vid)))
            .GroupBy(e => string.IsNullOrWhiteSpace(e.VendorName) ? "(no vendor name)" : e.VendorName)
            .Select(g => (Vendor: g.Key, Total: g.Sum(e => e.Amount))).OrderByDescending(x => x.Total).ToList();
        var entries = db.TimeClockEntries.Include(t => t.Employee).Include(t => t.Project)
            .Include(t => t.WorkOrder).ThenInclude(w => w!.Client).Include(t => t.WorkOrder).ThenInclude(w => w!.Project).ToList();
        var rates = LaborCostService.BuildRates(entries, db.WorkOrders.ToList(), co);
        var lab = entries.Where(t => t.Hours > 0 && InY(t.ClockIn)).OrderBy(t => t.ClockIn).ToList();

        var netYear = months.Sum(m => m.Net);
        var mTot = miles.Sum(m => m.Miles);
        var mRate = co.MileageRate;
        var mDed = miles.Sum(m => m.Miles * (m.RatePerMile > 0 ? m.RatePerMile : mRate));
        var setAside = Math.Max(0, netYear - mDed) * co.TaxSetAsidePct / 100m;

        var pl = payroll
            ? new ReportDef { Id = "pl", Title = "Profit & Loss",
                Description = "Month-by-month income, expenses, payroll and net cash, with sales tax invoiced and collected.",
                Head = new[] { "Month", "Invoiced", "Payments received", "Expenses", "Payroll (gross)", "Net cash", "Sales tax invoiced", "Sales tax collected" },
                Rows = months.Select(r => new object?[] { r.Label, r.Issued, r.Paid, r.Spent, r.Pay, r.Net, r.Tax, r.TaxPaid }).ToList(),
                MoneyCols = new[] { 1, 2, 3, 4, 5, 6, 7 }, SumCols = new[] { 1, 2, 3, 4, 5, 6, 7 } }
            : new ReportDef { Id = "pl", Title = "Profit & Loss",
                Description = "Month-by-month income, expenses and net cash before payroll, with sales tax invoiced and collected.",
                Head = new[] { "Month", "Invoiced", "Payments received", "Expenses", "Net before payroll", "Sales tax invoiced", "Sales tax collected" },
                Rows = months.Select(r => new object?[] { r.Label, r.Issued, r.Paid, r.Spent, r.Paid - r.Spent, r.Tax, r.TaxPaid }).ToList(),
                MoneyCols = new[] { 1, 2, 3, 4, 5, 6 }, SumCols = new[] { 1, 2, 3, 4, 5, 6 } };

        return new List<ReportDef>
        {
            pl,
            new() { Id = "inv", Title = "Invoice Register",
                Description = "Every invoice dated this year with subtotal, tax, total, amount paid and balance due.",
                Head = new[] { "Invoice", "Date", "Client", "Status", "Subtotal", "Tax", "Total", "Paid", "Balance" },
                Rows = invs.Select(d => new object?[] { "#" + d.Number, d.Date, d.CustomerName, d.Status, d.Subtotal, d.Tax, d.Total, d.AmountPaid, d.Balance }).ToList(),
                MoneyCols = new[] { 4, 5, 6, 7, 8 }, SumCols = new[] { 4, 5, 6, 7, 8 } },
            new() { Id = "pay", Title = "Payments Received",
                Description = "Each payment collected this year with date, client, invoice, method and reference.",
                Head = new[] { "Date", "Invoice", "Client", "Method", "Reference", "Amount" },
                Rows = pays.Select(x => new object?[] { x.p.Date, "#" + x.d.Number, x.d.CustomerName, x.p.Method, x.p.Reference, x.p.Amount }).ToList(),
                MoneyCols = new[] { 5 }, SumCols = new[] { 5 } },
            new() { Id = "exp", Title = "Expense Ledger",
                Description = "Every business expense with vendor, category, linked invoice, cost and the price billed to the customer.",
                Head = new[] { "Date", "Vendor", "Category", "Description", "Invoice", "Cost", "Billed price" },
                Rows = exs.Select(e => new object?[] { e.Date, e.VendorName, e.Category, e.Description,
                    e.DocumentId is int di && invNum.TryGetValue(di, out var n) ? "#" + n : "", e.Amount, e.IsBilled ? e.BilledPrice : null }).ToList(),
                MoneyCols = new[] { 5, 6 }, SumCols = new[] { 5, 6 } },
            new() { Id = "tax", Title = "Sales Tax Summary",
                Description = "Sales tax invoiced and sales tax actually collected on payments, by month. Useful for your sales tax return.",
                Head = new[] { "Month", "Tax invoiced", "Tax collected" },
                Rows = months.Select(r => new object?[] { r.Label, r.Tax, r.TaxPaid }).ToList(),
                MoneyCols = new[] { 1, 2 }, SumCols = new[] { 1, 2 } },
            new() { Id = "sub", Title = "Subcontractors (1099)",
                Description = $"Subcontractor payments by vendor. Paying {thr:C0} or more in {year} normally needs a 1099-NEC ($600 through 2025, $2,000 from 2026). Confirm with your accountant.",
                Head = new[] { "Vendor", "Total paid", "1099 needed" },
                Rows = subs.Select(x => new object?[] { x.Vendor, x.Total, x.Total >= thr ? "Yes" : "No" }).ToList(),
                MoneyCols = new[] { 1 }, SumCols = new[] { 1 } },
            new() { Id = "pr", Title = "Payroll Register",
                Description = "Gross pay, withholding and net pay for every employee on every payroll run this year.",
                Head = new[] { "Pay date", "Employee", "Hours", "Gross", "Withheld", "Net" },
                Rows = runs.SelectMany(r => r.Items.Select(i => new object?[] { r.RunDate, i.EmployeeName, i.RegularHours + i.OvertimeHours, i.GrossPay, i.Withheld, i.NetPay })).ToList(),
                MoneyCols = new[] { 3, 4, 5 }, SumCols = new[] { 2, 3, 4, 5 } },
            new() { Id = "mi", Title = "Mileage Log",
                Description = $"Business miles logged this year with the deduction at each trip's rate (default {mRate:C} per mile).",
                Head = new[] { "Date", "From", "To", "Purpose", "Miles", "Deduction" },
                Rows = miles.Select(x => new object?[] { x.Date, x.From, x.To, x.Purpose, x.Miles, x.Miles * (x.RatePerMile > 0 ? x.RatePerMile : mRate) }).ToList(),
                MoneyCols = new[] { 5 }, SumCols = new[] { 4, 5 } },
            new() { Id = "lab", Title = "Labor Hours by Job",
                Description = "Every time-clock entry this year with the employee, work order or project it was charged to, hours and labor cost.",
                Head = new[] { "Date", "Employee", "Job", "Project", "Hours", "Rate", "Labor cost" },
                Rows = lab.Select(t =>
                {
                    var r = rates.TryGetValue(t.Id, out var x) ? x : co.LaborRate2;
                    var proj = t.Project?.Name ?? t.WorkOrder?.Project?.Name ?? "";
                    return new object?[] { t.ClockIn.Date, t.Employee?.Name ?? "", LaborCostService.JobLabel(t), proj, Math.Round(t.Hours, 2, System.MidpointRounding.AwayFromZero), r, Math.Round(t.Hours * r, 2, System.MidpointRounding.AwayFromZero) };
                }).ToList(),
                MoneyCols = new[] { 5, 6 }, SumCols = new[] { 4, 6 } },
            new() { Id = "tp", Title = "Tax Planning",
                Description = "Net cash, mileage deduction and a suggested amount to set aside for taxes. A planning aid only.",
                Head = new[] { "Item", "Amount" },
                Rows = new List<object?[]>
                {
                    new object?[] { "Net cash for the year", netYear.ToString("C") },
                    new object?[] { "Business miles", mTot.ToString("N0") },
                    new object?[] { "Mileage deduction", mDed.ToString("C") },
                    new object?[] { $"Suggested set-aside ({co.TaxSetAsidePct:0.#}% of net after mileage)", setAside.ToString("C") },
                } },
        };
    }

    public static string ExportPdf(ReportDef r, int year, Company co)
    {
        Paper.Setup();
        var path = Path.Combine(AppDbContext.PdfFolder, $"{Safe(r.Title)}-{year}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        var totals = r.Totals();
        // Old Reports print preview (.rview): "Title · year" heading over the report table, total row in bold.
        QuestPDF.Fluent.Document.Create(c => c.Page(page =>
        {
            Paper.Setup(page, r.Head.Length > 6, 0.4f);
            page.DefaultTextStyle(x => x.FontFamily(Paper.Fonts).FontSize(10.5f).FontColor(QuestPDF.Helpers.Colors.Black));
            page.Content().Column(col =>
            {
                col.Item().PaddingVertical(14).Text($"{r.Title} · {year}").FontSize(15.75f).Bold();
                Paper.ReportTable(col, r.Head,
                    r.Rows.Select(row => Enumerable.Range(0, r.Head.Length).Select(i => r.Display(row[i], i)).ToArray()),
                    totals == null || r.Rows.Count == 0 ? null : Enumerable.Range(0, r.Head.Length).Select(i => r.Display(totals[i], i)).ToArray());
                if (r.Rows.Count == 0) col.Item().Padding(13.5f).Text($"Nothing recorded for {year}.");
            });
        })).GeneratePdfSafely(path);
        return path;
    }

    private static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-').ToArray()).Trim('-');
}
