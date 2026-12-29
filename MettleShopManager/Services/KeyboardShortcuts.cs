using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MettleShopManager.Services;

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

        if (e.Key == Key.P && (Keyboard.Modifiers == ModifierKeys.Control || Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            // Ctrl+P / Ctrl+Shift+P (old File > Print / Print Preview): the window's print or PDF button.
            if (Press(w, t => t.StartsWith("Print") || t.StartsWith("Preview") || t.StartsWith("Save PDF") || t.Contains("PDF"))) e.Handled = true;
        }
        else if (e.Key == Key.E && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (Press(w, t => t.StartsWith("Export"))) e.Handled = true;
        }
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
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
            // Any open drop-down in the window: Esc just closes that list.
            if (Find<ComboBox>(w).Any(c => c.IsDropDownOpen) || Find<DatePicker>(w).Any(c => c.IsDropDownOpen)) return;
            // The project window is a big page of work: Esc never closes it (use Close).
            if (w.GetType().Name == "ProjectEditWindow") return;
            // Esc while typing in a grid cell cancels that cell's edit (DataGrid's own behavior);
            // it must not close the whole window and throw away everything else that was entered.
            for (var d = Keyboard.FocusedElement as DependencyObject; d != null; d = (d is Visual ? VisualTreeHelper.GetParent(d) : null) ?? LogicalTreeHelper.GetParent(d))
            {
                if (d is DataGridCell { IsEditing: true }) return;
                if (d is ComboBox { IsDropDownOpen: true } || d is DatePicker { IsDropDownOpen: true }) return;
                if (d is Window) break;
            }
            e.Handled = true;
            w.Close();
        }
    }

    /// <summary>Clicks the first visible, enabled button under <paramref name="root"/> whose text matches.</summary>
    public static bool Press(DependencyObject root, System.Func<string, bool> match)
    {
        var b = Find<Button>(root).FirstOrDefault(x => x.IsVisible && x.IsEnabled && x.Content is string s && match(s.Trim()));
        if (b == null) return false;
        if (b.Command != null)
        {
            if (b.Command.CanExecute(b.CommandParameter)) b.Command.Execute(b.CommandParameter);
        }
        else b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    }

    public static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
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
