using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace HandyPaperForces.Services;

/// <summary>
/// Stops one button from acting twice by accident: the second click of a double-click is ignored,
/// and so is a click that was made while the button's previous click was still being handled
/// (Windows queues those and would otherwise replay them as soon as the first one finishes).
/// </summary>
public static class DoubleClickGuard
{
    private class Box { public bool Busy; public int EndTick = int.MinValue; }
    private static readonly ConditionalWeakTable<ButtonBase, Box> Boxes = new();
    private const int SettleMs = 250;

    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnPress), true);
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick), true);
    }

    private static void OnPress(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ButtonBase b || b is ToggleButton) return; // checkboxes/radios may be clicked quickly on purpose
        var box = Boxes.GetOrCreateValue(b);
        if (e.ClickCount > 1 || box.Busy || unchecked(e.Timestamp - box.EndTick) < SettleMs)
            e.Handled = true;
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase b || b is ToggleButton) return;
        var box = Boxes.GetOrCreateValue(b);
        box.Busy = true;
        // Runs right after this click (and everything it does) has been handled.
        b.Dispatcher.InvokeAsync(() => { box.Busy = false; box.EndTick = Environment.TickCount; }, DispatcherPriority.Send);
    }
}
