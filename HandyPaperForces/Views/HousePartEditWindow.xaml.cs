using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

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
        using (var db = new HandyPaperForces.Data.AppDbContext())
        {
            var n = _vm.PartNumber.Trim().ToLower();
            if (System.Linq.Enumerable.Any(db.HouseParts, h => h.Id != (_vm.SavedId ?? 0) && h.PartNumber.ToLower() == n) ||
                System.Linq.Enumerable.Any(db.Parts, p => p.PartNumber.ToLower() == n))
            {
                MessageBox.Show("A part with that number already exists.", "House part", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        _vm.Save();
        Docs.Bind(null, _vm.SavedId, _vm.Revision);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (System.InvalidOperationException) { Close(); }
    }
}
