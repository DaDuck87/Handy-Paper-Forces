using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HandyPaperForces.Services;

/// <summary>
/// App-wide shortcuts for editor windows: Ctrl+S presses the window's Save button,
/// Esc closes the window (the main window and the sign-in window are left alone).
/// </summary>
public static class KeyboardShortcuts
{
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKey));
    }

    private static void OnKey(object sender, KeyEventArgs e)
    {
        if (sender is not Window w || w is MainWindow || w.GetType().Name == "LoginWindow" || e.Handled) return;

        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            // Commit the text box being typed in first, so its value is saved.
            if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            var save = Find<Button>(w).FirstOrDefault(b => b.IsVisible && b.IsEnabled && b.Content is string s && (s == "Save" || s == "Save sheet"));
            if (save != null)
            {
                save.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (save.Command?.CanExecute(save.CommandParameter) == true) save.Command.Execute(save.CommandParameter);
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true } || Keyboard.FocusedElement is DatePicker { IsDropDownOpen: true }) return;
            e.Handled = true;
            w.Close();
        }
    }

    private static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        var n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) yield return t;
            foreach (var x in Find<T>(c)) yield return x;
        }
    }
}
