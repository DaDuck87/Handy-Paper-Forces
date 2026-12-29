using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>Every project's change orders.</summary>
public partial class ChangeOrdersView : UserControl
{
    private const string Waiting = "Waiting (draft or sent)", All = "All";

    public ChangeOrdersView()
    {
        InitializeComponent();
        FilterBox.ItemsSource = new[] { All, Waiting, ChangeOrder.Approved, ChangeOrder.Declined };
        FilterBox.SelectedIndex = 0;   // fills the list
    }

    private void Reload()
    {
        using var db = new AppDbContext();
        var pick = FilterBox.SelectedItem as string ?? All;
        var rows = db.ChangeOrders.AsNoTracking().Include(c => c.Items).Include(c => c.Project).ToList()
            .Where(c => pick == All || (pick == Waiting ? c.IsPending : c.Status == pick))
            .OrderByDescending(c => c.Date).ThenByDescending(c => c.Id).ToList();
        List.ItemsSource = rows;
        TotalText.Text = rows.Count == 0 ? "No change orders here yet." : $"{rows.Count} listed, {rows.Sum(c => c.Price):C}";
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => Reload();

    private void New_Click(object sender, RoutedEventArgs e) => Show(null);
    private void Open_Click(object sender, RoutedEventArgs e) => OpenSelected();
    private void List_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenSelected() { if (List.SelectedItem is ChangeOrder c) Show(c.Id); }

    private void Show(int? id)
    {
        new ChangeOrderEditWindow(id) { Owner = Window.GetWindow(this) }.ShowRecord();
        Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is ChangeOrder c && DeleteAsk(c)) Reload();
    }

    /// <summary>Asks, then deletes. True when the lists need reading again.</summary>
    public static bool DeleteAsk(ChangeOrder c)
    {
        if (!c.IsApproved && MessageBox.Show($"Delete {c.NumberLabel} ({c.Title})? It goes to the trash for 30 days.", "Delete change order",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;
        if (ChangeOrderRules.Delete(c.Id) is string problem)
            MessageBox.Show(problem, "Delete change order", MessageBoxButton.OK, MessageBoxImage.Information);
        return true;
    }
}
