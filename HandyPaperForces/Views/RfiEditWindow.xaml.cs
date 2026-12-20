using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class RfiEditWindow : Window
{
    private readonly RfiEditViewModel _vm;

    public RfiEditWindow(Rfi rfi)
    {
        InitializeComponent();
        _vm = new RfiEditViewModel(rfi);
        DataContext = _vm;
        Title = rfi.Id == 0 ? "New RFI" : $"RFI:{_vm.Model.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Model.Subject))
        {
            MessageBox.Show("Subject is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        DialogResult = true;
    }

    private void Pdf_Click(object sender, RoutedEventArgs e) => MakePdf(false);
    private void PdfEmail_Click(object sender, RoutedEventArgs e) => MakePdf(true);

    private void MakePdf(bool email)
    {
        if (string.IsNullOrWhiteSpace(_vm.Model.Subject))
        {
            MessageBox.Show("Subject is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        try
        {
            var path = HandyPaperForces.Services.RfqRfiPdfBuilder.GenerateRfi(_vm.Model.Id);
            if (email)
            {
                using var db = new HandyPaperForces.Data.AppDbContext();
                var co = db.Companies.Find(1);
                var proj = _vm.SelectedProject?.Name;
                HandyPaperForces.Services.RfqRfiPdfBuilder.Email(_vm.Model.ToEmail, $"{co?.Name} Request for Information RFI:{_vm.Model.Number}",
                    $"Hello,\n\nAttached is Request for Information RFI:{_vm.Model.Number}{(string.IsNullOrWhiteSpace(proj) ? "" : $" for {proj}")}.\n\nThank you,\n{co?.Name}\n{co?.Phone}", path);
            }
            else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (System.Exception ex) { MessageBox.Show(this, "Couldn't make the PDF: " + ex.Message, "RFI PDF", MessageBoxButton.OK, MessageBoxImage.Warning); }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
