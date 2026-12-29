using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MettleShopManager.Services;

/// <summary>
/// Shows that a Save worked: when a Save button is clicked and the window stays open with no
/// message popping up (a message means something needed fixing), the button turns a darker shade
/// and reads "Saved ✓". It goes back to normal as soon as something is changed again.
/// </summary>
public static class SaveFeedback
{
    private sealed class State { public object? Content; public bool Shown; }
    private static readonly ConditionalWeakTable<Button, State> States = new();

    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
    }

    public static bool IsSaveButton(Button b)
    {
        var text = (States.TryGetValue(b, out var st) && st.Shown ? st.Content : b.Content) as string;
        return text != null && text.Trim().StartsWith("Save", StringComparison.OrdinalIgnoreCase)
               && !text.Contains("as", StringComparison.OrdinalIgnoreCase)       // "Save as template...", "Save as PDF"
               && !text.Contains("PDF", StringComparison.OrdinalIgnoreCase);
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || !IsSaveButton(b) || Window.GetWindow(b) is not Window w) return;
        Reset(b);
        // A message box during the save means it didn't go through (or needs attention): watch for one.
        bool dialogSeen = false;
        var watch = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(80) };
        watch.Tick += (_, _) => { if (DialogOpen()) dialogSeen = true; };
        watch.Start();
        b.Dispatcher.BeginInvoke(new Action(() =>
        {
            watch.Stop();
            if (dialogSeen || DialogOpen() || !w.IsVisible || !b.IsVisible) return;
            Show(b);
        }), DispatcherPriority.ContextIdle);
    }

    /// <summary>Turns the window's Save button(s) back to normal (called when something is edited).</summary>
    public static void ResetWindow(Window w)
    {
        foreach (var b in KeyboardShortcuts.Find<Button>(w))
            if (States.TryGetValue(b, out var st) && st.Shown) Reset(b);
    }

    private static void Show(Button b)
    {
        var st = States.GetOrCreateValue(b);
        if (!st.Shown) st.Content = b.Content;
        st.Shown = true;
        var baseColor = (b.Background as SolidColorBrush)?.Color ?? Color.FromRgb(0xFF, 0x59, 0x10);
        var dark = Color.FromRgb((byte)(baseColor.R * 0.62), (byte)(baseColor.G * 0.62), (byte)(baseColor.B * 0.62));
        b.Background = new SolidColorBrush(dark);
        b.Content = "Saved \u2713";
        b.ToolTip = $"Saved at {DateTime.Now:h:mm tt}";
    }

    private static void Reset(Button b)
    {
        if (!States.TryGetValue(b, out var st) || !st.Shown) return;
        st.Shown = false;
        b.ClearValue(Control.BackgroundProperty);
        b.Content = st.Content;
        b.ClearValue(FrameworkElement.ToolTipProperty);
    }

    // ---- message box detection (a standard Windows dialog owned by this program's UI thread) ----
    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

    private static bool DialogOpen()
    {
        bool found = false;
        try
        {
            EnumThreadWindows(GetCurrentThreadId(), (h, _) =>
            {
                var sb = new StringBuilder(32);
                GetClassName(h, sb, sb.Capacity);
                if (sb.ToString() == "#32770" && IsWindowVisible(h)) { found = true; return false; }
                return true;
            }, IntPtr.Zero);
        }
        catch { }
        return found;
    }
}
