using HandyPaperForces.Models;

namespace HandyPaperForces.Services;

/// <summary>Holds the logged-in user for the lifetime of the app session.</summary>
public static class CurrentSession
{
    public static User? CurrentUser { get; set; }
    public static bool IsAdmin => CurrentUser?.Role == "Admin";
}
