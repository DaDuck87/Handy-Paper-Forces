using System.Windows;
using System.Windows.Input;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;

namespace MettleShopManager;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
        LoadSavedBounds();
        Closing += (_, _) => SaveBounds();
    }

    /// <summary>Like the old app, the window opens where it was last left, at the same size.</summary>
    private void LoadSavedBounds()
    {
        try
        {
            var parts = (MettleShopManager.Data.AppConfig.GetWindowBounds() ?? "").Split(',');
            if (parts.Length < 5) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double l = double.Parse(parts[0], inv), t = double.Parse(parts[1], inv), w = double.Parse(parts[2], inv), h = double.Parse(parts[3], inv);
            // Only if it still fits on the desktop (a monitor may have been unplugged).
            if (w < 600 || h < 400 || l + 100 > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth ||
                t + 50 > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight ||
                l + w < SystemParameters.VirtualScreenLeft + 100 || t < SystemParameters.VirtualScreenTop - 10) return;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l; Top = t; Width = w; Height = h;
            if (parts[4] == "1") WindowState = WindowState.Maximized;
        }
        catch { /* first run or unreadable: use the defaults */ }
    }

    private void SaveBounds()
    {
        try
        {
            var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            MettleShopManager.Data.AppConfig.SetWindowBounds(string.Join(",", r.Left.ToString(inv), r.Top.ToString(inv), r.Width.ToString(inv),
                r.Height.ToString(inv), WindowState == WindowState.Maximized ? "1" : "0"));
        }
        catch { }
    }

    /// <summary>Mouse side buttons: back (XButton1) and forward (XButton2), like a web browser.</summary>
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (DataContext is not MainViewModel vm) return;
        var cmd = e.ChangedButton switch { MouseButton.XButton1 => vm.BackCommand, MouseButton.XButton2 => vm.ForwardCommand, _ => null };
        if (cmd == null) return;
        if (cmd.CanExecute(null)) cmd.Execute(null);
        e.Handled = true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if ((e.Key == Key.Right || e.SystemKey == Key.Right) && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (vm.ForwardCommand.CanExecute(null)) vm.ForwardCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if ((e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt) || (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt))
        {
            if (vm.BackCommand.CanExecute(null)) vm.BackCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && vm.ShowGlobalSearchCommand.CanExecute(null))
        {
            vm.ShowGlobalSearchCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
        {
            // Old File > New: makes whatever the current page is about (an invoice anywhere else).
            e.Handled = true;
            switch (vm.ActivePage)
            {
                case "estimates": vm.NewEstimateCommand.Execute(null); break;
                case "workorders": case "calendar": vm.NewWorkOrderCommand.Execute(null); break;
                case "projects": case "schedule": vm.NewProjectCommand.Execute(null); break;
                case "clients": vm.NewClientCommand.Execute(null); break;
                case "employees": vm.NewEmployeeCommand.Execute(null); break;
                case "invoices": case "dashboard": vm.NewInvoiceCommand.Execute(null); break;
                default:
                    if (!(Body.Content is DependencyObject page && KeyboardShortcuts.Press(page, t => t.StartsWith("+"))))
                        vm.NewInvoiceCommand.Execute(null);
                    break;
            }
        }
        else if (e.Key == Key.P && (Keyboard.Modifiers == ModifierKeys.Control || Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            e.Handled = true;
            if (!(Body.Content is DependencyObject page && KeyboardShortcuts.Press(page, t => t.StartsWith("Print") || t.Contains("PDF"))))
                MessageBox.Show(this, "There is nothing to print on this page. Open a document, report or chart and press Ctrl+P there.", "Print",
                    MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else if (e.Key == Key.E && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            e.Handled = true;
            if (!(Body.Content is DependencyObject page && KeyboardShortcuts.Press(page, t => t.StartsWith("Export"))))
                vm.ShowReportsCommand.Execute(null);
        }
        else if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            vm.ShowSettingsCommand.Execute(null);
        }
    }
}
