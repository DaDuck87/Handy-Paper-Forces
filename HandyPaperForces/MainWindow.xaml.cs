using System.Windows;
using System.Windows.Input;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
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
    }
}
