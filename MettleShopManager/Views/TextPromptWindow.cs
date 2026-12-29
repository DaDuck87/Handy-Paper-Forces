using System.Windows;
using System.Windows.Controls;

namespace MettleShopManager.Views;

/// <summary>Asks for a line or two of text.</summary>
public class TextPromptWindow : Window
{
    private readonly TextBox _text = new() { Height = 70, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private TextPromptWindow(string title, string question, string okLabel, bool required)
    {
        Title = title;
        Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");
        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(_text);
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = okLabel };
        ok.SetResourceReference(StyleProperty, "AccentButton");
        ok.Click += (_, _) => DialogResult = true;
        if (required)
        {
            ok.IsEnabled = false;
            _text.TextChanged += (_, _) => ok.IsEnabled = !string.IsNullOrWhiteSpace(_text.Text);
        }
        buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        Content = root;
        Loaded += (_, _) => _text.Focus();
    }

    /// <summary>What was typed (may be empty unless required), or null when cancelled.</summary>
    public static string? Ask(Window? owner, string title, string question, string okLabel, bool required = false)
    {
        var w = new TextPromptWindow(title, question, okLabel, required) { Owner = owner ?? ActiveWindow() };
        return w.ShowDialog() == true ? w._text.Text.Trim() : null;
    }

    private static Window? ActiveWindow()
    {
        foreach (Window w in Application.Current.Windows) if (w.IsActive) return w;
        return Application.Current.MainWindow;
    }
}
