using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class HousePartEditWindow : Window
{
    private readonly HousePartEditViewModel _vm;

    public HousePartEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new HousePartEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New house part" : "Edit house part";
        Docs.Bind(null, _vm.SavedId, _vm.Revision);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.PartNumber) || string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Part number and name are required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        using (var db = new MettleShopManager.Data.AppDbContext())
        {
            var n = _vm.PartNumber.Trim().ToLower();
            if (System.Linq.Enumerable.Any(db.HouseParts, h => h.Id != (_vm.SavedId ?? 0) && h.PartNumber.ToLower() == n) ||
                System.Linq.Enumerable.Any(db.Parts, p => p.PartNumber.ToLower() == n))
            {
                MessageBox.Show("A part with that number already exists.", "House part", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        if (!_vm.Save()) return;
        Docs.Bind(null, _vm.SavedId, _vm.Revision);
    }

    /// <summary>Saves the part (with its current BOM) so the BOM tools work on what is on screen.</summary>
    private bool EnsureSaved()
    {
        Save_Click(this, new RoutedEventArgs());
        return _vm.SavedId != null;
    }

    private void Release_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSaved()) return;
        if (MessageBox.Show(this, $"Release a new revision? Revision {_vm.Revision} is saved in the history.", "Release new revision",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var rev = MettleShopManager.Services.BomTools.Release(_vm.SavedId!.Value);
        _vm.Revision = rev;
        Docs.Bind(null, _vm.SavedId, _vm.Revision);
        MessageBox.Show(this, $"This part is now at revision {rev}.", "Release new revision", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSaved()) return;
        MettleShopManager.Services.BomTools.ShowHistory(this, _vm.SavedId!.Value, $"{_vm.PartNumber} {_vm.Name}", _vm.Revision);
    }

    private void CopyBom_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureSaved()) return;
        System.Collections.Generic.List<MettleShopManager.Models.HousePart> others;
        using (var db = new MettleShopManager.Data.AppDbContext())
            others = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(db.HouseParts, h => h.Id != _vm.SavedId), h => h.PartNumber));
        if (others.Count == 0) { MessageBox.Show(this, "There is no other house part to copy to.", "Copy BOM"); return; }
        var target = MettleShopManager.Services.BomTools.Pick(this, "Copy BOM", "Copy this bill of materials to which house part? Its current lines are replaced.", others, h => $"{h.PartNumber} — {h.Name}");
        if (target == null) return;
        var n = MettleShopManager.Services.BomTools.CopyTo(_vm.SavedId!.Value, target.Id);
        MessageBox.Show(this, $"BOM copied ({n} line(s)) to {target.PartNumber}.", "Copy BOM", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (System.InvalidOperationException) { Close(); }
    }
}
