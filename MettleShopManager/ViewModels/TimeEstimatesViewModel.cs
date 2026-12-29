using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class TimeEstimatesViewModel : ViewModelBase
{
    public ObservableCollection<TimeEstimate> Estimates { get; } = new();

    private TimeEstimate? _selected;
    public TimeEstimate? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public TimeEstimatesViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Estimates.Clear();
        using var db = new AppDbContext();
        foreach (var e in db.TimeEstimates.Include(e => e.Client).Include(e => e.Items).OrderByDescending(e => e.Date))
            Estimates.Add(e);
    }

    private void New()
    {
        var win = new TimeEstimateEditWindow(null);
        win.ShowRecord();
        Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new TimeEstimateEditWindow(Selected.Id);
        win.ShowRecord();
        Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete estimate \"{Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete estimate", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.TimeEstimates.Find(Selected.Id);
        if (entity != null)
        {
            db.TimeEstimates.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
