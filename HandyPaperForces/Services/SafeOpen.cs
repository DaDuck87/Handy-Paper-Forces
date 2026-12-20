using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace HandyPaperForces.Services;

/// <summary>Opens an attached file with its usual program. A file that would RUN rather than open
/// (a program, script or shortcut) asks first, since with a shared data folder someone else may have
/// attached it.</summary>
public static class SafeOpen
{
    private static readonly string[] Runnable =
    {
        ".exe", ".com", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".msi", ".msp",
        ".scr", ".pif", ".lnk", ".url", ".hta", ".jar", ".cpl", ".reg", ".appref-ms", ".application", ".gadget", ".inf",
    };

    public static bool IsRunnable(string path) => Runnable.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static void Open(string path)
    {
        if (IsRunnable(path) &&
            MessageBox.Show($"\"{Path.GetFileName(path)}\" is a program or script, not a document. Opening it would run it on this PC.\n\n" +
                            "Only run it if you know where it came from. Run it?", "Run this file?",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
