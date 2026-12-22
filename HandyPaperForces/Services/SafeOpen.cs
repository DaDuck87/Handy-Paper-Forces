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
        // Attachments live in the data folder. A stored path that leads anywhere else (a damaged or
        // edited database) is not opened.
        try
        {
            var root = Path.GetFullPath(HandyPaperForces.Data.AppDbContext.DataFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("This attachment points outside the program's data folder, so it wasn't opened.", "Attachment",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        catch { return; }
        if (IsRunnable(path) &&
            MessageBox.Show($"\"{Path.GetFileName(path)}\" is a program or script, not a document. Opening it would run it on this PC.\n\n" +
                            "Only run it if you know where it came from. Run it?", "Run this file?",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
