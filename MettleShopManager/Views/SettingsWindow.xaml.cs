using System.Windows;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class SettingsWindow : Window
{
    public const int GeneralTab = 0, UsersTab = 1, DataTab = 2, PriceListTab = 3, ActivityTab = 4;

    private readonly SettingsViewModel _vm;

    public SettingsWindow(int tab = GeneralTab)
    {
        InitializeComponent();
        _vm = new SettingsViewModel();
        DataContext = _vm;
        CategoryColumn.ItemsSource = _vm.PriceCategories;
        if (!_vm.IsAdmin) tab = GeneralTab;
        Tabs.SelectedIndex = tab;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var err = _vm.Save();
        if (err != null)
        {
            MessageBox.Show(err, "Check settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        OfferRestartIfThemeChanged();
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        // Appearance choices are per-computer and cheap -- keep them even on Close.
        Data.AppConfig.SetTheme(_vm.Theme);
        Data.AppConfig.SetAutoLockMinutes(_vm.AutoLock?.Minutes ?? 0);
        OfferRestartIfThemeChanged();
        DialogResult = false;
    }

    private void OfferRestartIfThemeChanged()
    {
        if (!_vm.ThemeChanged) return;
        var r = MessageBox.Show("The new theme takes effect after a restart. Restart Mettle Shop Manager now?",
            "Theme", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (r == MessageBoxResult.Yes)
            Dispatcher.BeginInvoke(new System.Action(DataMaintenanceService.RestartApp));
    }
}
