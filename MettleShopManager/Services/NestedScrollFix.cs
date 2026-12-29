using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MettleShopManager.Services;

/// <summary>
/// Lists and text boxes inside a scrolling page: the mouse wheel scrolls the inner list until it
/// reaches its top or bottom, then the page around it carries on scrolling. A list that has nothing
/// to scroll passes the wheel straight to the page. (Without this, a list under the mouse swallowed
/// the wheel and the page wouldn't move.)
/// </summary>
public static class NestedScrollFix
{
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnPreviewMouseWheel));
        EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnComboWheel));
    }

    /// <summary>The wheel over a closed drop-down box scrolls the page instead of changing the box's choice
    /// (scrolling down a page used to flip the Gantt's chart scale, or a task's status, by accident).</summary>
    private static void OnComboWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ComboBox cb || cb.IsDropDownOpen || e.Delta == 0) return;
        e.Handled = true;
        var outer = NearestScrollViewer(Parent(cb));
        while (outer != null && !CanScroll(outer, e.Delta)) outer = ParentScrollViewer(outer);
        outer?.ScrollToVerticalOffset(outer.VerticalOffset - e.Delta / 120.0 * 48);
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ScrollViewer sv || e.Delta == 0) return;
        if (Keyboard.Modifiers != ModifierKeys.None) return;   // Shift/Ctrl+wheel keep their own meaning
        // Only the scroll area nearest the mouse decides (the preview runs from the outside in).
        if (NearestScrollViewer(e.OriginalSource as DependencyObject) != sv) return;
        if (CanScroll(sv, e.Delta)) return;                    // the inner list still has room: let it scroll

        var outer = ParentScrollViewer(sv);
        while (outer != null && !CanScroll(outer, e.Delta)) outer = ParentScrollViewer(outer);
        if (outer == null) return;
        e.Handled = true;
        outer.ScrollToVerticalOffset(outer.VerticalOffset - e.Delta / 120.0 * 48);
    }

    private static bool CanScroll(ScrollViewer sv, int delta)
        => sv.ScrollableHeight > 0.5 && (delta > 0 ? sv.VerticalOffset > 0.5 : sv.VerticalOffset < sv.ScrollableHeight - 0.5);

    private static ScrollViewer? NearestScrollViewer(DependencyObject? d)
    {
        for (; d != null; d = Parent(d))
        {
            if (d is ScrollViewer s) return s;
            if (d.GetType().Name == "PopupRoot") return null;   // drop-down lists don't hand the wheel to the page
        }
        return null;
    }

    private static ScrollViewer? ParentScrollViewer(ScrollViewer sv) => NearestScrollViewer(Parent(sv));

    private static DependencyObject? Parent(DependencyObject d)
        => d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
}
