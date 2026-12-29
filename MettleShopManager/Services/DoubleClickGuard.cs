using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace MettleShopManager.Services;

/// <summary>
/// Stops one button from acting twice by accident: the second click of a double-click is ignored,
/// and so is a click that was made while the button's previous click was still being handled
/// (Windows queues those and would otherwise replay them as soon as the first one finishes).
/// A button that has never been clicked is never blocked.
/// </summary>
public static class DoubleClickGuard
{
    private class Box { public bool Busy; public bool HasEnded; public int EndTick; }
    private static readonly ConditionalWeakTable<ButtonBase, Box> Boxes = new();
    private const int SettleMs = 250;

    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnPress), true);
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick), true);
    }

    /// <summary>True when a press at <paramref name="pressTick"/> should be ignored.</summary>
    public static bool ShouldIgnore(int clickCount, bool busy, bool hasEnded, int endTick, int pressTick)
    {
        if (clickCount > 1 || busy) return true;
        if (!hasEnded) return false;
        // Milliseconds from the end of the last click to this press (negative = pressed while it was
        // still running). Both come from the same system tick counter; wrap-around is handled by
        // the unchecked subtraction. Anything outside a short window is a normal click.
        var since = unchecked(pressTick - endTick);
        return since > -60_000 && since < SettleMs;
    }

    private static void OnPress(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ButtonBase b || b is ToggleButton) return; // checkboxes/radios may be clicked quickly on purpose
        try
        {
            var box = Boxes.GetOrCreateValue(b);
            if (ShouldIgnore(e.ClickCount, box.Busy, box.HasEnded, box.EndTick, e.Timestamp))
                e.Handled = true;
        }
        catch { /* never block a click because of the guard itself */ }
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase b || b is ToggleButton) return;
        var box = Boxes.GetOrCreateValue(b);
        box.Busy = true;
        // Runs right after this click (and everything it does) has been handled.
        b.Dispatcher.InvokeAsync(() => { box.Busy = false; box.HasEnded = true; box.EndTick = Environment.TickCount; }, DispatcherPriority.Send);
    }
}
