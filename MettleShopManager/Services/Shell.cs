using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MettleShopManager.Services;

/// <summary>Opens a file, folder, link or email with whatever Windows uses for it, on a background thread.
/// Opening a PDF hands it to the PDF viewer (often Acrobat); if the viewer or the printer it talks to is
/// stuck, doing that on the program's own thread froze the whole program.</summary>
public static class Shell
{
    /// <summary>Shows an error to the user (set by the app at start-up).</summary>
    public static Action<string>? ShowError;

    public static void Open(string target, string? arguments = null)
    {
        Task.Run(() =>
        {
            try
            {
                var psi = arguments == null ? new ProcessStartInfo(target) : new ProcessStartInfo(target, arguments);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex) { ShowError?.Invoke($"Windows couldn't open it:\n{target}\n\n{ex.Message}"); }
        });
    }
}
