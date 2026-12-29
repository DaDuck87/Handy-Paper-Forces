using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>What one of a system type is built from: assemblies and how many of each (a Unit, which is
/// made of Panels, which are made of parts...). Adding the system to a project fills all of it in.</summary>
public class SystemContentsWindow : Window
{
    private sealed class Row { public int AssemblyId { get; init; } public string Name { get; init; } = ""; public decimal Quantity { get; set; } = 1; }

    private readonly int _systemId;
    private readonly ObservableCollection<Row> _rows = new();
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 8, 0, 0),
    };

    public SystemContentsWindow(SystemType system)
    {
        _systemId = system.Id;
        Title = "What's in " + system.Name;
        Width = 620; SizeToContent = SizeToContent.Height; MaxHeight = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");

        using var db = new AppDbContext();
        var library = db.Assemblies.OrderBy(a => a.Name).ToList();
        foreach (var sa in db.SystemTypeAssemblies.Include(x => x.Assembly).Where(x => x.SystemTypeId == _systemId).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList())
            if (sa.Assembly != null) _rows.Add(new Row { AssemblyId = sa.AssemblyId, Name = sa.Assembly.Name, Quantity = sa.Quantity });

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
            Text = $"The assemblies one {system.Name} is built from, and how many of each. Assemblies can hold other assemblies (set under Manufacturing > Assemblies), so list only the top ones here. Picking this system on a project fills in everything below them.",
        });
        var pick = new ComboBox { ItemsSource = library, DisplayMemberPath = "Name", Width = 300 };
        var qty = new TextBox { Text = "1", Width = 60, Margin = new Thickness(8, 0, 0, 0) };
        var add = new Button { Content = "Add", Margin = new Thickness(8, 0, 0, 0) };
        add.SetResourceReference(StyleProperty, "AccentButton");
        var remove = new Button { Content = "Remove", Margin = new Thickness(8, 0, 0, 0) };
        add.Click += (_, _) =>
        {
            if (pick.SelectedItem is not Assembly a) return;
            decimal.TryParse(qty.Text, out var q); if (q <= 0) q = 1;
            var existing = _rows.FirstOrDefault(r => r.AssemblyId == a.Id);
            if (existing != null) existing.Quantity += q; else _rows.Add(new Row { AssemblyId = a.Id, Name = a.Name, Quantity = q });
            _grid.Items.Refresh();
        };
        remove.Click += (_, _) => { if (_grid.SelectedItem is Row r) _rows.Remove(r); };
        var bar = new WrapPanel();
        bar.Children.Add(pick); bar.Children.Add(new TextBlock { Text = "Qty", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
        bar.Children.Add(qty); bar.Children.Add(add); bar.Children.Add(remove);
        root.Children.Add(bar);

        _grid.Columns.Add(new DataGridTextColumn { Header = "ASSEMBLY", Binding = new System.Windows.Data.Binding("Name") { Mode = System.Windows.Data.BindingMode.OneWay }, IsReadOnly = true, Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "QTY PER SYSTEM", Binding = new System.Windows.Data.Binding("Quantity"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.ItemsSource = _rows;
        root.Children.Add(_grid);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        var save = new Button { Content = "Save" };
        save.SetResourceReference(StyleProperty, "AccentButton");
        save.Click += (_, _) => Save();
        buttons.Children.Add(cancel); buttons.Children.Add(save);
        root.Children.Add(buttons);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Save()
    {
        _grid.CommitEdit(DataGridEditingUnit.Row, true);
        using var db = new AppDbContext();
        db.SystemTypeAssemblies.RemoveRange(db.SystemTypeAssemblies.Where(x => x.SystemTypeId == _systemId));
        int n = 0;
        foreach (var r in _rows)
            db.SystemTypeAssemblies.Add(new SystemTypeAssembly { SystemTypeId = _systemId, AssemblyId = r.AssemblyId, Quantity = r.Quantity <= 0 ? 1 : r.Quantity, SortOrder = n++ });
        db.SaveChanges();
        DialogResult = true;
    }
}
