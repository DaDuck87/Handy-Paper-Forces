using System;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

/// <summary>Vendor page: totals, on-time delivery, purchase orders, payments and the parts they supply.</summary>
public partial class VendorDetailWindow : Window
{
    private readonly int _id;

    public VendorDetailWindow(int vendorId)
    {
        InitializeComponent();
        _id = vendorId;
        Load();
    }

    private void Load()
    {
        using var db = new AppDbContext();
        var r = VendorRow.Build(db, _id).FirstOrDefault();
        if (r == null) { Close(); return; }
        var v = r.Vendor;
        Title = $"Vendor: {v.Name}";
        NameText.Text = v.Name;
        Metrics.Children.Clear();
        AddMetric(r.Ordered.ToString("C"), "Total ordered");
        AddMetric(r.Paid.ToString("C"), "Total paid");
        AddMetric(r.Owed.ToString("C"), "Balance owed");
        AddMetric(r.OnTimeText, "On-time delivery");
        InfoText.Text = string.Join("\n", new[]
        {
            (string.IsNullOrWhiteSpace(v.Contact) ? "No contact name" : "Contact: " + v.Contact) + (string.IsNullOrWhiteSpace(v.Code) ? "" : "  ·  Code " + v.Code),
            r.ContactLine.Length > 0 ? r.ContactLine : "No phone or email on file",
            v.Address,
        }.Where(s => !string.IsNullOrWhiteSpace(s)));
        TermsText.Text = string.Join(" · ", new[]
        {
            string.IsNullOrWhiteSpace(v.Terms) ? "" : "Terms: " + v.Terms,
            v.LeadDays > 0 ? $"Lead time {v.LeadDays} days" : "",
            v.Quality > 0 ? $"Quality {v.Quality}/5" : "",
            v.Approved ? "Approved vendor" : "Not approved",
            v.Notes,
        }.Where(s => !string.IsNullOrWhiteSpace(s)));
        PoGrid.ItemsSource = r.Pos.Select(o => new
        {
            o.Id, o.Number, Project = o.Project?.Name ?? "—", o.Date, o.Status, o.Total,
            Paid = r.PaidByPo.TryGetValue(o.Id, out var p) ? p : 0,
            Balance = o.Status == "Cancelled" ? 0 : Math.Max(0, o.Total - (r.PaidByPo.TryGetValue(o.Id, out var p2) ? p2 : 0)),
        }).ToList();
        PayGrid.ItemsSource = r.Payments;
        PartGrid.ItemsSource = db.Parts.Where(p => p.VendorId == _id).OrderBy(p => p.PartNumber).ToList();
    }

    private void AddMetric(string value, string label)
    {
        var b = new Border { Style = (Style)FindResource("MetricCard") };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, Style = (Style)FindResource("MetricNum") });
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("MetricLbl") });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void PoGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (PoGrid.SelectedItem == null) return;
        var id = (int)PoGrid.SelectedItem.GetType().GetProperty("Id")!.GetValue(PoGrid.SelectedItem)!;
        new PurchaseOrderEditWindow(id) { Owner = this }.ShowRecord();
        Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        using var db = new AppDbContext();
        var v = db.Vendors.Find(_id);
        if (v == null) return;
        if (new VendorEditWindow(v) { Owner = this }.ShowRecord() == true) Load();
    }

    private void NewPo_Click(object sender, RoutedEventArgs e)
    {
        new PurchaseOrderEditWindow(null, _id) { Owner = this }.ShowRecord();
        Load();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
