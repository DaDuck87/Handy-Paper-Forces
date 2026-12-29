using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

/// <summary>Manufacturing > System Types: the systems you build and their saved estimator defaults.</summary>
public class SystemTypesViewModel : ViewModelBase
{
    public ObservableCollection<SystemType> Systems { get; } = new();
    private SystemType? _selected;
    public SystemType? Selected { get => _selected; set => Set(ref _selected, value); }

    public RelayCommand AddCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand MoveUpCommand { get; }
    public RelayCommand MoveDownCommand { get; }

    public SystemTypesViewModel()
    {
        AddCommand = new RelayCommand(() =>
        {
            var s = new SystemType { Name = "New system", SortOrder = Systems.Count, ShopHours = ShopCalendar.HoursPerDay };
            Systems.Add(s);
            Selected = s;
        });
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        SaveCommand = new RelayCommand(Save);
        MoveUpCommand = new RelayCommand(() => Move(-1), () => Selected != null && Systems.IndexOf(Selected) > 0);
        MoveDownCommand = new RelayCommand(() => Move(1), () => Selected != null && Systems.IndexOf(Selected) < Systems.Count - 1);
        Reload();
    }

    public void Reload()
    {
        Systems.Clear();
        using var db = new AppDbContext();
        foreach (var s in db.SystemTypes.OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToList()) Systems.Add(s);
    }

    private void Move(int d)
    {
        if (Selected == null) return;
        var i = Systems.IndexOf(Selected);
        var keep = Selected;
        Systems.Move(i, i + d);
        Selected = keep;
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (MessageBox.Show($"Delete the \"{Selected.Name}\" system? Components tied to it switch to \"Every system\", and estimates using it keep their numbers.",
                "Delete system", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        if (Selected.Id != 0)
        {
            using var db = new AppDbContext();
            var e = db.SystemTypes.Find(Selected.Id);
            if (e != null) { db.SystemTypes.Remove(e); db.SaveChanges(); }
        }
        Systems.Remove(Selected);
    }

    private void Save()
    {
        if (Systems.Any(s => string.IsNullOrWhiteSpace(s.Name)))
        {
            MessageBox.Show("Every system needs a name.", "System types", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Systems.GroupBy(s => s.Name.Trim().ToLowerInvariant()).Any(g => g.Count() > 1))
        {
            MessageBox.Show("Two systems have the same name.", "System types", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        using var db = new AppDbContext();
        int order = 0;
        foreach (var s in Systems)
        {
            var e = s.Id == 0 ? new SystemType() : db.SystemTypes.Find(s.Id) ?? new SystemType();
            e.Name = s.Name.Trim(); e.Notes = s.Notes; e.SortOrder = order++;
            e.Width = s.Width; e.Height = s.Height;
            e.MultSingle = s.MultSingle; e.MultDouble = s.MultDouble; e.MultTriple = s.MultTriple;
            e.QtySingle = s.QtySingle; e.QtyDouble = s.QtyDouble; e.QtyTriple = s.QtyTriple;
            e.Structures = s.Structures; e.ShopHours = s.ShopHours; e.Workers = s.Workers;
            if (e.Id == 0) db.SystemTypes.Add(e);
        }
        db.SaveChanges();
        Reload();
        MessageBox.Show("System types saved.", "System types", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
