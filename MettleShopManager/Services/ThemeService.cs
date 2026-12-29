using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MettleShopManager.Data;
using Microsoft.Win32;

namespace MettleShopManager.Services;

/// <summary>
/// Light / dark theme. Applied once at startup, before any window is created, by swapping the
/// palette brushes in App.xaml (every view uses those) and the Windows system-color brushes
/// that built-in controls (text boxes, drop-downs, date pickers, grids) draw with.
/// Changing the theme takes effect after the app restarts.
/// </summary>
public static class ThemeService
{
    public static bool IsDark { get; private set; }

    public static bool ResolveDark(string setting)
    {
        if (setting == "Dark") return true;
        if (setting == "Light") return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int v) return v == 0;
        }
        catch { }
        return false;
    }

    public static void Apply(Application app)
    {
        IsDark = ResolveDark(AppConfig.GetTheme());
        var r = app.Resources;

        Color ink, bg, surface, line, line2, muted, chip, brand;
        if (IsDark)
        {
            ink = C("#E6EDF3"); bg = C("#0E1620"); surface = C("#17222D"); line = C("#2A3846");
            line2 = C("#3A4B5B"); muted = C("#9DB0C0"); chip = C("#22303D"); brand = C("#6FA0FF");
        }
        else
        {
            ink = C("#0F2A5E"); bg = C("#F1F4F6"); surface = C("#FFFFFF"); line = C("#DFE7EC");
            line2 = C("#CBD7DE"); muted = C("#5F7485"); chip = C("#EDF3F6"); brand = C("#0038A8");
        }

        r["DarkBrush"] = B(ink);
        r["BgBrush"] = B(bg);
        r["SurfaceBrush"] = B(surface);
        r["LineBrush"] = B(line);
        r["Line2Brush"] = B(line2);
        r["MutedBrush"] = B(muted);
        r["ChipBrush"] = B(chip);
        r["BrandBrush"] = B(brand);
        r["DangerTextBrush"] = B(IsDark ? C("#FF7A7A") : C("#B4232D"));

        // Default text color for every window (inherited by all text inside it).
        var inkBrush = B(ink);
        try
        {
            Control.ForegroundProperty.OverrideMetadata(typeof(Window),
                new FrameworkPropertyMetadata(inkBrush, FrameworkPropertyMetadataOptions.Inherits));
        }
        catch
        {
            // Fallback: set it on each window as it initializes.
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is Window w && w.ReadLocalValue(Control.ForegroundProperty) == DependencyProperty.UnsetValue)
                        w.Foreground = inkBrush;
                }));
        }

        if (!IsDark) return;

        // System colors used by stock control templates (drop-down lists, calendars, grids, menus).
        r[SystemColors.WindowBrushKey] = B(surface);
        r[SystemColors.WindowTextBrushKey] = B(ink);
        r[SystemColors.ControlBrushKey] = B(chip);
        r[SystemColors.ControlTextBrushKey] = B(ink);
        r[SystemColors.ControlLightBrushKey] = B(line);
        r[SystemColors.ControlLightLightBrushKey] = B(surface);
        r[SystemColors.ControlDarkBrushKey] = B(line2);
        r[SystemColors.GrayTextBrushKey] = B(muted);
        r[SystemColors.MenuBrushKey] = B(surface);
        r[SystemColors.MenuTextBrushKey] = B(ink);
        r[SystemColors.InfoBrushKey] = B(chip);
        r[SystemColors.InfoTextBrushKey] = B(ink);
        r[SystemColors.HighlightBrushKey] = B(C("#2F5FB8"));
        r[SystemColors.HighlightTextBrushKey] = B(Colors.White);
        r[SystemColors.InactiveSelectionHighlightBrushKey] = B(C("#2A4470"));
        r[SystemColors.InactiveSelectionHighlightTextBrushKey] = B(Colors.White);
    }

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}
