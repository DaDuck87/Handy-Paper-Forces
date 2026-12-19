using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;

namespace HandyPaperForces.ViewModels;

public class Report1099ViewModel : ViewModelBase
{
    public ObservableCollection<int> Years { get; } = new();

    private int _selectedYear = DateTime.Today.Year;
    public int SelectedYear
    {
        get => _selectedYear;
        set { if (Set(ref _selectedYear, value)) Reload(); }
    }

    public ObservableCollection<Report1099Row> Rows { get; } = new();

    public RelayCommand RefreshCommand { get; }

    public Report1099ViewModel()
    {
        using var db = new AppDbContext();
        var years = db.Expenses.Select(e => e.Date.Year).Distinct().OrderByDescending(y => y).ToList();
        if (!years.Contains(DateTime.Today.Year)) years.Insert(0, DateTime.Today.Year);
        foreach (var y in years) Years.Add(y);

        RefreshCommand = new RelayCommand(Reload);
        Reload();
    }

    public void Reload()
    {
        Rows.Clear();
        using var db = new AppDbContext();

        // SQLite's EF Core provider can't translate Sum() over decimal into SQL, so pull the
        // matching expense/vendor rows into memory first, then group and sum client-side.
        var query = db.Expenses
            .Where(e => e.VendorId != null && e.Date.Year == SelectedYear)
            .Join(db.Vendors.Where(v => v.Is1099Subcontractor), e => e.VendorId, v => v.Id,
                  (e, v) => new { e.Amount, VendorName = v.Name, VendorTaxId = v.TaxId })
            .AsEnumerable()
            .GroupBy(x => new { x.VendorName, x.VendorTaxId })
            .Select(g => new Report1099Row
            {
                VendorName = g.Key.VendorName,
                TaxId = g.Key.VendorTaxId,
                TotalPaid = g.Sum(x => x.Amount)
            })
            .Where(r => r.TotalPaid >= 600m)
            .OrderByDescending(r => r.TotalPaid)
            .ToList();

        foreach (var r in query) Rows.Add(r);
    }
}
