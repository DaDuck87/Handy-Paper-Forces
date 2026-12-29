using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class PayrollRunsViewModel : ViewModelBase
{
    public ObservableCollection<PayrollRun> Runs { get; } = new();

    private PayrollRun? _selected;
    public PayrollRun? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public PayrollRunsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Runs.Clear();
        using var db = new AppDbContext();
        foreach (var r in db.PayrollRuns.Include(r => r.Items).OrderByDescending(r => r.PeriodEnd))
            Runs.Add(r);
    }

    private void New()
    {
        var win = new PayrollRunEditWindow(null);
        win.ShowRecord();
        Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new PayrollRunEditWindow(Selected.Id);
        win.ShowRecord();
        Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (Selected.Status == "Finalized")
        {
            MessageBox.Show("This payroll run is finalized, so it's locked. An Admin can open it and reopen it first if it really should be deleted.",
                "Payroll run locked", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var r = MessageBox.Show($"Delete the payroll run for {Selected.PeriodStart:d} - {Selected.PeriodEnd:d}? This cannot be undone.",
            "Delete payroll run", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.PayrollRuns.Find(Selected.Id);
        if (entity != null)
        {
            db.PayrollRuns.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
