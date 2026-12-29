using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MettleShopManager.Services;

/// <summary>
/// Keeps every window inside the screen it opens on: a window taller or wider than the
/// screen's usable area (above the taskbar) is shrunk to fit, and one that hangs off an edge is
/// moved back on, so buttons along the bottom (Save, Close) can always be reached.
/// </summary>
public static class WindowFit
{
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => { if (s is Window w) Fit(w); }));
    }

    public static void Fit(Window w)
    {
        try
        {
            if (w.WindowState != WindowState.Normal) return;
            var area = WorkAreaFor(w);
            if (area.IsEmpty || area.Width < 200 || area.Height < 200) return;
            var r = Fit(new Rect(w.Left, w.Top, w.ActualWidth > 0 ? w.ActualWidth : w.Width, w.ActualHeight > 0 ? w.ActualHeight : w.Height), area);
            // Every window opens centered on its screen.
            r = new Rect(area.Left + (area.Width - r.Width) / 2, area.Top + (area.Height - r.Height) / 2, r.Width, r.Height);
            if (double.IsNaN(r.Width) || double.IsNaN(r.Height)) return;
            if (r.Height < (w.ActualHeight > 0 ? w.ActualHeight : w.Height) - 0.5)
            {
                if (w.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight)
                    w.SizeToContent = w.SizeToContent == SizeToContent.WidthAndHeight ? SizeToContent.Width : SizeToContent.Manual;
                if (w.MinHeight > r.Height) w.MinHeight = r.Height;
                w.Height = r.Height;
            }
            if (r.Width < (w.ActualWidth > 0 ? w.ActualWidth : w.Width) - 0.5)
            {
                if (w.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight)
                    w.SizeToContent = w.SizeToContent == SizeToContent.WidthAndHeight ? SizeToContent.Height : SizeToContent.Manual;
                if (w.MinWidth > r.Width) w.MinWidth = r.Width;
                w.Width = r.Width;
            }
            if (Math.Abs(r.Left - w.Left) > 0.5) w.Left = r.Left;
            if (Math.Abs(r.Top - w.Top) > 0.5) w.Top = r.Top;
        }
        catch { /* never block a window from opening */ }
    }

    /// <summary>Pure math (tested): shrinks a window rectangle to the work area and moves it fully on screen.</summary>
    public static Rect Fit(Rect win, Rect area)
    {
        double wd = Math.Min(win.Width, area.Width), ht = Math.Min(win.Height, area.Height);
        double left = double.IsNaN(win.Left) ? area.Left : win.Left, top = double.IsNaN(win.Top) ? area.Top : win.Top;
        if (left + wd > area.Right) left = area.Right - wd;
        if (top + ht > area.Bottom) top = area.Bottom - ht;
        if (left < area.Left) left = area.Left;
        if (top < area.Top) top = area.Top;
        return new Rect(left, top, wd, ht);
    }

    /// <summary>Usable area (excluding the taskbar) of the monitor the window is on, in WPF units.</summary>
    private static Rect WorkAreaFor(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        var src = PresentationSource.FromVisual(w);
        if (hwnd == IntPtr.Zero || src?.CompositionTarget == null) return SystemParameters.WorkArea;
        var mon = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref info)) return SystemParameters.WorkArea;
        var m = src.CompositionTarget.TransformFromDevice;
        var tl = m.Transform(new Point(info.rcWork.Left, info.rcWork.Top));
        var br = m.Transform(new Point(info.rcWork.Right, info.rcWork.Bottom));
        return new Rect(tl, br);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
}
