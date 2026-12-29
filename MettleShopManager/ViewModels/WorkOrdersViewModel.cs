using System;
using MettleShopManager.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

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

    private string _search = "";
    public string Search { get => _search; set { if (Set(ref _search, value)) Reload(); } }
    public string[] StatusFilters { get; } = new[] { "All" }.Concat(WorkOrder.Statuses).ToArray();
    private string _statusFilter = "All";
    public string StatusFilter { get => _statusFilter; set { if (Set(ref _statusFilter, value)) Reload(); } }

    // Old Work Orders page metrics.
    public int NewOrScheduled { get; private set; }
    public int InProgress { get; private set; }
    public int CompletedThisMonth { get; private set; }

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

        var q = (Search ?? "").Trim().ToLowerInvariant();
        var all = query.OrderByDescending(w => w.Number).ToList();
        var today = DateTime.Today;
        NewOrScheduled = all.Count(w => w.Status == "New" || w.Status == "Scheduled");
        InProgress = all.Count(w => w.Status == "In Progress");
        CompletedThisMonth = all.Count(w => w.Status == "Completed" && (w.CompletedOn ?? w.Date) is DateTime c && c.Year == today.Year && c.Month == today.Month);
        OnPropertyChanged(nameof(NewOrScheduled)); OnPropertyChanged(nameof(InProgress)); OnPropertyChanged(nameof(CompletedThisMonth));
        foreach (var w in all)
        {
            if (StatusFilter != "All" && w.Status != StatusFilter) continue;
            if (q.Length > 0 && !$"{w.Number} {w.Client?.Name} {w.Job} {w.AssignedTo} {w.Project?.Name} {w.Status}".ToLowerInvariant().Contains(q)) continue;
            WorkOrders.Add(w);
        }
    }

    private void New()
    {
        var win = new WorkOrderEditWindow(null, _projectIdFilter);
        if (win.ShowRecord() == true) Reload();
    }

    public void Edit()
    {
        if (Selected == null) return;
        var win = new WorkOrderEditWindow(Selected.Id, _projectIdFilter);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete Work Order WO:{Selected.Number}? It goes to the trash for 30 days (Settings > Data & backups).",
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
