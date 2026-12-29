using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class UsersView : UserControl
{
    public UsersView()
    {
        InitializeComponent();
        DataContext = new UsersViewModel();
    }

    private void Manager_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: User u } box || DataContext is not UsersViewModel vm) return;
        vm.SetManager(u, box.IsChecked == true);
    }
}
