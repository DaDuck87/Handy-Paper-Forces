using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace MettleShopManager.Services;

/// <summary>Runs slow work (making a PDF) off the program's thread with a wait cursor, so the window
/// stays responsive. Returns the work's result, or rethrows its error.</summary>
public static class UiBusy
{
    public static async Task<T> Run<T>(Func<T> work)
    {
        var old = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        try { return await Task.Run(work); }
        finally { Mouse.OverrideCursor = old; }
    }
}
