using System;

namespace HandyPaperForces.Services;

/// <summary>How services ask the program to close (set by App at launch). Keeps those services free of
/// window code so the automated tests can use them.</summary>
public static class AppLifetime
{
    public static Action Shutdown { get; set; } = () => { };
}
