using System.Diagnostics;
using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ReminderEmailWindow : Window
{
    private readonly ReminderEmailViewModel _vm;

    public ReminderEmailWindow(AROverdueRow row)
    {
        InitializeComponent();
        _vm = new ReminderEmailViewModel(row);
        DataContext = _vm;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText($"To: {_vm.ToAddress}\nSubject: {_vm.Subject}\n\n{_vm.Body}");
        MessageBox.Show("Copied to clipboard.", "Reminder email", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OpenMailto_Click(object sender, RoutedEventArgs e)
    {
        var subject = System.Uri.EscapeDataString(_vm.Subject);
        var body = System.Uri.EscapeDataString(_vm.Body);
        var mailto = $"mailto:{System.Uri.EscapeDataString((_vm.ToAddress ?? "").Trim())}?subject={subject}&body={body}";
        try
        {
            Process.Start(new ProcessStartInfo(mailto) { UseShellExecute = true });
        }
        catch (System.Exception ex)
        {
            MessageBox.Show($"Could not open your email client: {ex.Message}", "Reminder email",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
