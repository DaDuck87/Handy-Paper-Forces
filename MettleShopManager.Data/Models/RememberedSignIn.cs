using System;

namespace MettleShopManager.Models;

/// <summary>One "Keep me logged in" on one PC. Only a hash of the code is kept here; the code itself
/// is on that PC (see Services/RememberedSignInService).</summary>
public class RememberedSignIn
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = "";
    /// <summary>The PC and Windows account it was made on ("OFFICE-PC\ryan"); it only works there.</summary>
    public string Pc { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime ExpiresAt { get; set; }
}
