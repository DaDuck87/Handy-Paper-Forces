namespace MettleShopManager.Models;

/// <summary>
/// A record that several people (or PCs sharing one data folder) may edit. Every save bumps
/// <see cref="Version"/> and stamps who saved it, so an editor that opened an older version can
/// warn before overwriting someone else's changes. Version is also an EF concurrency token, so
/// two saves racing at the same moment can't silently overwrite each other either.
/// </summary>
public interface IVersioned
{
    int Id { get; }
    int Version { get; set; }
    string ChangedBy { get; set; }
    string ChangedSession { get; set; }
    System.DateTime? ChangedAt { get; set; }
}
