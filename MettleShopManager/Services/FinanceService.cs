using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>Loads the money records once and answers the old app's "monthStats"-style questions.</summary>
public class FinanceData
{
    public List<Document> Invoices { get; } = new();
    public List<Expense> Expenses { get; } = new();
    public List<PayrollRun> PayrollRuns { get; } = new();
    public List<MileageEntry> Mileage { get; } = new();
    public Company Company { get; private set; } = new();

    public static FinanceData Load()
    {
        var f = new FinanceData();
        using var db = new AppDbContext();
        f.Invoices.AddRange(db.Documents.Include(d => d.Items).Include(d => d.Payments).Where(d => d.Type == DocType.Invoice).ToList());
        f.Expenses.AddRange(db.Expenses.ToList());
        f.PayrollRuns.AddRange(db.PayrollRuns.Include(r => r.Items).ToList());
        f.Mileage.AddRange(db.MileageEntries.ToList());
        f.Company = db.Companies.Find(1) ?? new Company();
        return f;
    }

    public static bool InMonth(DateTime d, int year, int month) => d.Year == year && d.Month == month;

    public decimal Invoiced(int y, int m) => Invoices.Where(d => InMonth(d.Date, y, m)).Sum(d => d.Total);
    public decimal PaymentsReceived(int y, int m) => Invoices.SelectMany(d => d.Payments).Where(p => InMonth(p.Date, y, m)).Sum(p => p.Amount);
    public decimal ExpensesIn(int y, int m) => Expenses.Where(e => InMonth(e.Date, y, m)).Sum(e => e.Amount);
    public decimal Payroll(int y, int m) => PayrollRuns.Where(r => InMonth(r.RunDate, y, m)).Sum(r => r.TotalGrossPay);
    public decimal TaxInvoiced(int y, int m) => Invoices.Where(d => InMonth(d.Date, y, m)).Sum(d => d.Tax);

    /// <summary>Sales tax inside the payments received in a month (each payment carries its invoice's tax share).</summary>
    public decimal TaxCollected(int y, int m) => Invoices.Sum(d =>
    {
        var share = d.Total > 0 ? d.Tax / d.Total : 0;
        return d.Payments.Where(p => InMonth(p.Date, y, m)).Sum(p => Math.Round(p.Amount * share, 2, MidpointRounding.AwayFromZero));
    });

    public decimal OutstandingReceivables => Invoices.Sum(d => Math.Max(0, d.Balance));
    public decimal NetCash(int y, int m) => PaymentsReceived(y, m) - ExpensesIn(y, m) - Payroll(y, m);

    public static IEnumerable<(int Year, int Month)> LastMonths(int y, int m, int count = 6)
    {
        var d = new DateTime(y, m, 1).AddMonths(-(count - 1));
        for (int i = 0; i < count; i++) { yield return (d.Year, d.Month); d = d.AddMonths(1); }
    }
}
