using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

/// <summary>Chooses a new backup password (typed twice), or asks for the one a protected backup was made with.</summary>
public class BackupPasswordWindow : Window
{
    private readonly PasswordBox _first = new() { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 8) };
    private readonly PasswordBox _second = new() { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
    private readonly bool _choosing;

    public string Password => _first.Password;

    public BackupPasswordWindow(bool choosing, string message = "")
    {
        _choosing = choosing;
        Title = "Backup password";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");
        _error.SetResourceReference(TextBlock.ForegroundProperty, "DangerTextBrush");

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
            Text = choosing
                ? "New backups will need this password to be opened on another computer. It can't be reset, so write it down and keep it somewhere safe."
                : message,
        });
        root.Children.Add(new Label { Content = "Backup password" });
        root.Children.Add(_first);
        if (choosing)
        {
            root.Children.Add(new Label { Content = "Type it again" });
            root.Children.Add(_second);
        }
        root.Children.Add(_error);
        var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var ok = new Button { Content = choosing ? "Set password" : "Open backup", IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        ok.SetResourceReference(StyleProperty, "AccentButton");
        ok.Click += Ok_Click;
        bar.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        bar.Children.Add(ok);
        root.Children.Add(bar);
        Content = root;
        Loaded += (_, _) => _first.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var problem = !_choosing ? (_first.Password == "" ? "Enter the backup password." : null)
            : AuthService.PasswordProblem(_first.Password) ?? (_first.Password != _second.Password ? "Passwords don't match." : null);
        if (problem != null) { _error.Text = problem; return; }
        DialogResult = true;
    }
}
