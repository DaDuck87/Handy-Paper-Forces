using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class BomItemEditWindow : Window
{
    public BomItemViewModel Result { get; }

    // excludeHousePartId: the HousePart being edited can't include itself as a component.
    public BomItemEditWindow(BomItemViewModel item, int? excludeHousePartId)
    {
        InitializeComponent();
        Result = item;
        Title = item.ComponentPart == null && item.ComponentHousePart == null ? "New BOM item" : "Edit BOM item";

        using var db = new AppDbContext();
        var parts = db.Parts.OrderBy(p => p.PartNumber).ToList();
        var houseParts = db.HouseParts
            .Where(h => excludeHousePartId == null || h.Id != excludeHousePartId)
            .OrderBy(h => h.PartNumber).ToList();

        PartBox.ItemsSource = parts;
        HousePartBox.ItemsSource = houseParts;

        if (item.ComponentHousePart != null)
        {
            ComponentTypeBox.SelectedIndex = 1;
            HousePartBox.SelectedItem = houseParts.FirstOrDefault(h => h.Id == item.ComponentHousePart.Id);
        }
        else if (item.ComponentPart != null)
        {
            ComponentTypeBox.SelectedIndex = 0;
            PartBox.SelectedItem = parts.FirstOrDefault(p => p.Id == item.ComponentPart.Id);
        }

        QuantityBox.Text = item.Quantity.ToString();
        ScrapBox.Text = item.ScrapPct.ToString("0.##");
        RefBox.Text = item.Reference;
        NoteBox.Text = item.Note;
        UpdateVisibility();
    }

    private void ComponentTypeBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        if (PartBox == null || HousePartBox == null) return;
        bool isPart = ComponentTypeBox.SelectedIndex == 0;
        PartBox.IsEnabled = isPart;
        HousePartBox.IsEnabled = !isPart;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(QuantityBox.Text, out var qty) || qty <= 0)
        {
            MessageBox.Show("Quantity must be a positive number.", "Invalid quantity", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        bool isPart = ComponentTypeBox.SelectedIndex == 0;
        if (isPart && PartBox.SelectedItem is not Part)
        {
            MessageBox.Show("Select a part.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!isPart && HousePartBox.SelectedItem is not HousePart)
        {
            MessageBox.Show("Select a house part.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Result.Quantity = qty;
        Result.ScrapPct = decimal.TryParse(ScrapBox.Text, out var scrap) && scrap >= 0 ? scrap : 0;
        Result.Reference = RefBox.Text.Trim();
        Result.Note = NoteBox.Text.Trim();
        if (isPart)
        {
            Result.ComponentPart = PartBox.SelectedItem as Part;
            Result.ComponentHousePart = null;
        }
        else
        {
            Result.ComponentHousePart = HousePartBox.SelectedItem as HousePart;
            Result.ComponentPart = null;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
