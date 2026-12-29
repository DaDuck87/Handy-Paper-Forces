using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>
/// A simple cash-basis P&amp;L for an accountant: revenue is PAYMENTS RECEIVED in the date range
/// (not invoiced amounts -- what actually hit the bank), expenses are Expense entries by category
/// plus payroll gross pay as its own category (left out, and said so, for roles without Payroll Runs), for a date range.
/// </summary>
public class AccountantReportViewModel : ViewModelBase
{
    private DateTime _dateFrom = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
    public DateTime DateFrom { get => _dateFrom; set => Set(ref _dateFrom, value); }

    private DateTime _dateTo = DateTime.Today;
    public DateTime DateTo { get => _dateTo; set => Set(ref _dateTo, value); }

    public decimal TotalRevenue { get; private set; }
    public decimal TotalExpenses { get; private set; }
    public decimal NetIncome => TotalRevenue - TotalExpenses;
    public bool IncludesPayroll { get; } = PageAccess.CanSeePayroll;
    public string ExpensesText => $"{AccountantReportPdfBuilder.ExpensesLabel(IncludesPayroll)}: {TotalExpenses:C}";
    public string NetText => $"{AccountantReportPdfBuilder.NetLabel(IncludesPayroll)}: {NetIncome:C}";

    public ObservableCollection<AccountantCategoryRow> ExpensesByCategory { get; } = new();

    public RelayCommand RefreshCommand { get; }
    public RelayCommand ExportPdfCommand { get; }

    public AccountantReportViewModel()
    {
        RefreshCommand = new RelayCommand(Reload);
        ExportPdfCommand = new RelayCommand(ExportPdf);
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();

        // SQLite's EF Core provider can't translate Sum() over decimal into SQL, so the
        // amounts have to be pulled into memory before summing/grouping.
        TotalRevenue = db.Payments
            .Where(p => p.Date >= DateFrom.Date && p.Date <= DateTo.Date)
            .AsEnumerable()
            .Sum(p => p.Amount);

        ExpensesByCategory.Clear();

        var expenseTotals = db.Expenses
            .Where(e => e.Date >= DateFrom.Date && e.Date <= DateTo.Date)
            .AsEnumerable()
            .GroupBy(e => e.Category)
            .Select(g => new AccountantCategoryRow { Category = g.Key, Total = g.Sum(e => e.Amount) })
            .OrderByDescending(r => r.Total)
            .ToList();

        var payrollTotal = !IncludesPayroll ? 0 : db.PayrollRuns
            .Include(r => r.Items)
            .Where(r => r.RunDate >= DateFrom.Date && r.RunDate <= DateTo.Date)
            .AsEnumerable()
            .Sum(r => r.TotalGrossPay);

        if (payrollTotal > 0)
            expenseTotals.Add(new AccountantCategoryRow { Category = "Payroll", Total = payrollTotal });

        foreach (var row in expenseTotals.OrderByDescending(r => r.Total))
            ExpensesByCategory.Add(row);

        TotalExpenses = expenseTotals.Sum(r => r.Total);

        OnPropertyChanged(nameof(TotalRevenue));
        OnPropertyChanged(nameof(TotalExpenses));
        OnPropertyChanged(nameof(NetIncome));
        OnPropertyChanged(nameof(ExpensesText));
        OnPropertyChanged(nameof(NetText));
    }

    private void ExportPdf()
    {
        try
        {
            var path = AccountantReportPdfBuilder.Generate(DateFrom, DateTo, TotalRevenue, TotalExpenses, ExpensesByCategory, IncludesPayroll);
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not generate the PDF: {ex.Message}", "Export", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
