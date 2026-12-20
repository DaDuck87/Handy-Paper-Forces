using System;
using System.Diagnostics;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Services;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class PurchaseOrderEditWindow : Window
{
    private readonly PurchaseOrderEditViewModel _vm;

    public PurchaseOrderEditWindow(int? id, int? presetVendorId = null, int? presetProjectId = null)
    {
        InitializeComponent();
        _vm = new PurchaseOrderEditViewModel(id, presetVendorId, presetProjectId);
        DataContext = _vm;
        Title = $"Purchase Order PO:{_vm.Number}";
        HeaderText.Text = $"Purchase Order PO:{_vm.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e) => _vm.Save();

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_vm.Save()) return;
            var path = PurchaseOrderPdfBuilder.Generate(_vm.SavedId!.Value);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show("Could not create the PDF: " + ex.Message, "Purchase order"); }
    }

    private void Email_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_vm.Save()) return;
            var path = PurchaseOrderPdfBuilder.Generate(_vm.SavedId!.Value);
            using var db = new AppDbContext();
            var co = db.Companies.Find(1) ?? new Models.Company();
            var body = $"Hello,\n\nPlease see purchase order PO:{_vm.Number}" + (_vm.SelectedProject != null ? $" for {_vm.SelectedProject.Name}" : "") +
                       $". The PDF is saved at:\n{path}\n(attach it to this email).\n\nThank you,\n{co.Name}\n{co.Phone}";
            var url = $"mailto:{Uri.EscapeDataString(_vm.SelectedVendor?.Email ?? "")}?subject={Uri.EscapeDataString($"{co.Name} Purchase Order PO:{_vm.Number}")}&body={Uri.EscapeDataString(body)}";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show("Could not open your email program: " + ex.Message, "Email purchase order"); }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (InvalidOperationException) { Close(); }
    }
}
