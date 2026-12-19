using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class WorkOrdersViewModel : ViewModelBase
{
    // When set, this list only shows (and creates) work orders for one project --
    // this is the "deep link" surface shown inside a Project's editor.
    private readonly int? _projectIdFilter;

    public string Title => _projectIdFilter == null ? "Work Orders" : "Work Orders for this project";

    public ObservableCollection<WorkOrder> WorkOrders { get; } = new();

    private WorkOrder? _selected;
    public WorkOrder? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public WorkOrdersViewModel(int? projectIdFilter = null)
    {
        _projectIdFilter = projectIdFilter;
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        WorkOrders.Clear();
        using var db = new AppDbContext();
        var query = db.WorkOrders.Include(w => w.Client).Include(w => w.Project).AsQueryable();
        if (_projectIdFilter is int pid)
            query = query.Where(w => w.ProjectId == pid);

        foreach (var w in query.OrderByDescending(w => w.Number))
            WorkOrders.Add(w);
    }

    private void New()
    {
        var win = new WorkOrderEditWindow(null, _projectIdFilter);
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new WorkOrderEditWindow(Selected.Id, _projectIdFilter);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete Work Order #{Selected.Number}? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.WorkOrders.Find(Selected.Id);
        if (entity != null)
        {
            db.WorkOrders.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
