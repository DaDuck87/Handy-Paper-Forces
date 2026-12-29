namespace MettleShopManager.Models;

/// <summary>A named role the admin sets up (Office, Shop floor, Bookkeeper...), with the pages it may open.
/// Users have one role by name. "Admin" is built in: it opens everything and can't be renamed or removed.</summary>
public class AppRole
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Page keys this role may open, comma separated (see PageAccess).</summary>
    public string Pages { get; set; } = "";
    public string Notes { get; set; } = "";
}
