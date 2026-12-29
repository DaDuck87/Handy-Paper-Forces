using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MettleShopManager.Services;

/// <summary>
/// The old program's "Leave without saving?" check. Any editor window (one with a Save button)
/// is marked changed when the user types, picks or ticks something in it; Save clears the mark.
/// Closing a changed window asks first.
/// </summary>
public static class UnsavedChangesGuard
{
    private class State { public bool Dirty; public bool Hooked; public DateTime ReadyAt = DateTime.MaxValue; public bool Bypass; }
    private static readonly ConditionalWeakTable<Window, State> States = new();

    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
        EventManager.RegisterClassHandler(typeof(Window), TextBoxBase.TextChangedEvent, new RoutedEventHandler(OnInput));
        EventManager.RegisterClassHandler(typeof(Window), Selector.SelectionChangedEvent, new RoutedEventHandler(OnInput));
        EventManager.RegisterClassHandler(typeof(Window), ToggleButton.CheckedEvent, new RoutedEventHandler(OnInput));
        EventManager.RegisterClassHandler(typeof(Window), ToggleButton.UncheckedEvent, new RoutedEventHandler(OnInput));
        EventManager.RegisterClassHandler(typeof(Window), DatePicker.SelectedDateChangedEvent, new RoutedEventHandler(OnInput));
        // On the button itself, so it runs before the button's own Click handler (which may close the window).
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
    }

    /// <summary>For changes made without typing (e.g. dragging a Gantt bar).</summary>
    public static void MarkDirty(DependencyObject inside)
    {
        if (Window.GetWindow(inside) is Window w && w is not MainWindow) { States.GetOrCreateValue(w).Dirty = true; SaveFeedback.ResetWindow(w); }
    }

    /// <summary>Lets a window close without asking (e.g. after it saved itself).</summary>
    public static void MarkSaved(Window w) => States.GetOrCreateValue(w).Dirty = false;

    /// <summary>Before an update: asks once about every window with unsaved changes. False = don't go on.</summary>
    public static bool AskBeforeUpdate(Window? owner)
    {
        var dirty = Application.Current.Windows.OfType<Window>()
            .Where(x => x.IsVisible && States.TryGetValue(x, out var xs) && xs.Dirty && !xs.Bypass && IsEditor(x)).ToList();
        if (dirty.Count == 0) return true;
        var text = "The program closes to install the update. These windows have changes that haven't been saved:\n\n" +
            string.Join("\n", dirty.Select(x => "  - " + x.Title)) + "\n\nUpdate anyway and lose those changes?";
        var r = owner != null
            ? MessageBox.Show(owner, text, "Unsaved changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(text, "Unsaved changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return r == MessageBoxResult.Yes;
    }

    /// <summary>Lets every window close without asking.</summary>
    public static void BypassAll()
    {
        foreach (var w in Application.Current.Windows.OfType<Window>()) States.GetOrCreateValue(w).Bypass = true;
    }

    private static bool IsEditor(Window w) => w is not MainWindow && w.GetType().Name != "LoginWindow" &&
        KeyboardShortcuts.Find<Button>(w).Any(b => b.Content is string s && s.Trim().StartsWith("Save", StringComparison.OrdinalIgnoreCase));

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Window w || e.OriginalSource != w) return;
        var st = States.GetOrCreateValue(w);
        // Ignore the values windows fill in while opening.
        st.ReadyAt = DateTime.Now.AddMilliseconds(700);
        if (st.Hooked) return;
        st.Hooked = true;
        if (w is MainWindow)
        {
            // Closing the program while editor windows still have unsaved changes asks once for all of them.
            w.Closing += (_, ce) =>
            {
                if (ce.Cancel) return;
                var dirty = Application.Current.Windows.OfType<Window>()
                    .Where(x => x != w && x.IsVisible && States.TryGetValue(x, out var xs) && xs.Dirty && !xs.Bypass && IsEditor(x)).ToList();
                if (dirty.Count == 0) return;
                var names = string.Join("\n", dirty.Select(x => "  - " + x.Title));
                if (MessageBox.Show(w, "These windows have changes that haven't been saved:\n\n" + names + "\n\nClose the program and lose those changes?",
                        "Unsaved changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    ce.Cancel = true;
                    dirty[0].Activate();
                    return;
                }
                foreach (var x in dirty) States.GetOrCreateValue(x).Bypass = true;
            };
            return;
        }
        w.Closing += (_, ce) =>
        {
            if (ce.Cancel || st.Bypass || !st.Dirty || !IsEditor(w)) return;
            if (MessageBox.Show(w, "You have changes that haven't been saved.\n\nLeave without saving?", "Unsaved changes",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                ce.Cancel = true;
        };
    }

    private static void OnInput(object sender, RoutedEventArgs e)
    {
        if (sender is not Window w || w is MainWindow) return;
        var st = States.GetOrCreateValue(w);
        if (DateTime.Now < st.ReadyAt || !w.IsActive) return;
        if (e.RoutedEvent == Selector.SelectionChangedEvent)
        {
            // Switching tabs isn't a change, and neither are the values the newly opened tab fills in.
            if (e.OriginalSource is TabControl) { st.ReadyAt = DateTime.Now.AddMilliseconds(400); return; }
            // Nor is selecting a row in a table.
            if (e.OriginalSource is DataGrid) return;
        }
        // Only count what the user did: the control (or something in it) has the keyboard focus or the mouse.
        if (e.OriginalSource is UIElement u && (u.IsKeyboardFocusWithin || u.IsMouseOver || IsInFocusedCell(u)))
        {
            st.Dirty = true;
            SaveFeedback.ResetWindow(w);
        }
    }

    private static bool IsInFocusedCell(UIElement u)
    {
        for (DependencyObject? d = u; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : null)
            if (d is DataGrid g) return g.IsKeyboardFocusWithin;
        return false;
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase b || Window.GetWindow(b) is not Window w || w is MainWindow) return;
        var text = (b.Content as string ?? "").Trim();
        var st = States.GetOrCreateValue(w);
        if (text.StartsWith("Save", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Post", StringComparison.OrdinalIgnoreCase))
            st.Dirty = false;   // saved (a failed check leaves the window open; new edits mark it again)
        else if (text is "Cancel" or "Discard")
            st.Bypass = true;   // the user chose to throw the changes away
    }
}
