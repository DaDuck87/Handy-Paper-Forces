using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>A project on the list, with the old list's money columns (owners only).</summary>
public class ProjectListRow
{
    public Project Project { get; init; } = null!;
    public int Number => Project.Number;
    public string NumberLabel => Project.NumberLabel;
    public string Name => Project.Name;
    public string ClientName => Project.Client?.Name ?? "";
    public string Location => Project.Location;
    public System.DateTime StartDate => Project.StartDate;
    public System.DateTime? EndDate => Project.EndDate;
    public string Status => Project.Status;
    /// <summary>Contract value, or the estimate sheet's price when there is no contract value.</summary>
    public decimal ContractOrEstimate { get; init; }
    public decimal Billed { get; init; }
    public decimal Received { get; init; }
    public decimal Spent { get; init; }
    public decimal ProfitToDate => Received - Spent;
}

public class ProjectsViewModel : ViewModelBase
{
    public ObservableCollection<ProjectListRow> Projects { get; } = new();

    private ProjectListRow? _selectedRow;
    public ProjectListRow? SelectedRow
    {
        get => _selectedRow;
        set { if (Set(ref _selectedRow, value)) { EditCommand?.RaiseCanExecuteChanged(); DeleteCommand?.RaiseCanExecuteChanged(); } }
    }
    public Project? Selected => SelectedRow?.Project;
    public bool ShowMoney => Services.CurrentSession.IsAdmin;

    public string[] StatusFilters { get; } = new[] { "All statuses", "Open (not done)" }.Concat(Project.Statuses).ToArray();
    private string _statusFilter = "Open (not done)";
    public string StatusFilter { get => _statusFilter; set { Set(ref _statusFilter, value); Reload(); } }
    private string _search = "";
    public string Search { get => _search; set { Set(ref _search, value); Reload(); } }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public ProjectsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Projects.Clear();
        using var db = new AppDbContext();
        var q = (Search ?? "").Trim().ToLowerInvariant();
        foreach (var p in db.Projects.Include(p => p.Client).Include(p => p.SheetLines).Include(p => p.ChangeOrders).ThenInclude(c => c.Items).AsSplitQuery().OrderByDescending(p => p.StartDate).ToList())
        {
            if (StatusFilter == "Open (not done)" && (p.Status == "Completed" || p.Status == "Cancelled")) continue;
            if (StatusFilter != "All statuses" && StatusFilter != "Open (not done)" && p.Status != StatusFilter) continue;
            if (q.Length > 0 && !($"{p.Number} {p.Name} {p.Location} {p.Client?.Name} {p.Notes}").ToLowerInvariant().Contains(q)) continue;
            decimal billed = 0, received = 0, spent = 0;
            if (ShowMoney)
            {
                try { var f = Services.ProjectFinance.Build(p.Id); billed = f.Billed; received = f.Received; spent = f.Spent; } catch { }
            }
            var direct = p.SheetLines.Sum(l => l.Amount);
            var sheetPrice = direct * (1 + p.SheetContingency / 100m) * (1 + p.SheetMarkup / 100m);
            Projects.Add(new ProjectListRow
            {
                Project = p, Billed = billed, Received = received, Spent = spent,
                ContractOrEstimate = (p.ContractValue > 0 ? p.ContractValue : System.Math.Round(sheetPrice, 2, System.MidpointRounding.AwayFromZero))
                    + p.ChangeOrders.Where(c => c.IsApproved).Sum(c => c.Price),
            });
        }
    }

    private void New()
    {
        var win = new ProjectEditWindow(null);
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new ProjectEditWindow(Selected.Id);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete project \"{Selected.Name}\"? This also deletes its tasks and attachments. It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Projects.Find(Selected.Id);
        if (entity != null)
        {
            // Hardware held for this project's assemblies goes back to stock.
            db.PartReservations.RemoveRange(db.PartReservations.Where(x => x.ProjectId == entity.Id && x.Status == "Open"
                && x.Notes == ProjectEditViewModel.HardwareReservationNote));
            db.Projects.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
