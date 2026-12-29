using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class MileageViewModel : ViewModelBase
{
    public ObservableCollection<MileageEntry> Entries { get; } = new();

    private MileageEntry? _selected;
    public MileageEntry? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public MileageViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public string MonthSummary { get; private set; } = "";

    public void Reload()
    {
        Entries.Clear();
        using var db = new AppDbContext();
        var now = System.DateTime.Today;
        var month = db.MileageEntries.Where(m => m.Date.Year == now.Year && m.Date.Month == now.Month).ToList();
        MonthSummary = $"This month: {month.Sum(m => m.Miles):N0} mi · mileage deduction {month.Sum(m => m.Reimbursement):C}";
        OnPropertyChanged(nameof(MonthSummary));
        foreach (var m in db.MileageEntries.Include(m => m.Employee).OrderByDescending(m => m.Date))
            Entries.Add(m);
    }

    private void New()
    {
        var win = new MileageEditWindow(new MileageEntry());
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new MileageEditWindow(Selected);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show("Delete this mileage entry? This cannot be undone.",
            "Delete entry", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.MileageEntries.Find(Selected.Id);
        if (entity != null)
        {
            db.MileageEntries.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
