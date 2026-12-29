using System;

namespace MettleShopManager.Services;

/// <summary>How services ask the program to close (set by App at launch). Keeps those services free of
/// window code so the automated tests can use them.</summary>
public static class AppLifetime
{
    public static Action Shutdown { get; set; } = () => { };
    /// <summary>Closes for an update without asking about unsaved changes (that was asked before the update started).</summary>
    public static Action ShutdownForUpdate { get; set; } = () => { };
}
