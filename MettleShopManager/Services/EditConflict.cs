using System;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>
/// "Someone else changed this record" check for editor windows. An editor remembers the
/// record's Version when it opens; on save, if the stored Version moved on because another PC
/// (or another copy of the program) saved it, the user chooses to overwrite or to stop.
/// Changes made by this same running copy (e.g. this window's own side-saves) don't count.
/// </summary>
public static class EditConflict
{
    public static int? CurrentVersion<T>(int? id) where T : class, IVersioned
    {
        if (id is not int i || i == 0) return null;
        try
        {
            using var db = new AppDbContext();
            return db.Set<T>().Where(e => e.Id == i).Select(e => (int?)e.Version).FirstOrDefault();
        }
        catch { return null; }
    }

    /// <summary>True when it's OK to save. Also arms EF's concurrency check against <paramref name="loadedVersion"/>
    /// (or the newer version, if the user chose to overwrite) so a save racing at the same instant still fails safely.</summary>
    public static bool Check(AppDbContext db, IVersioned entity, int? loadedVersion, string what)
    {
        if (entity.Id == 0 || loadedVersion is not int loaded) return true;
        var entry = db.Entry(entity);
        if (entity.Version == loaded || entity.ChangedSession == AppDbContext.SessionId)
        {
            return true; // EF already uses the version it just read as the concurrency value
        }

        var when = entity.ChangedAt is DateTime t ? (t.Date == DateTime.Today ? t.ToString("t") : t.ToString("g")) : "a moment ago";
        var who = string.IsNullOrWhiteSpace(entity.ChangedBy) ? "Someone else" : entity.ChangedBy;
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var msg = $"{who} saved this {what} at {when}, while you had it open.\n\n" +
                  "Yes: save your version anyway (it replaces theirs).\n" +
                  "No: don't save. Close this window and open it again to see their changes, then redo yours.";
        var r = owner != null
            ? MessageBox.Show(owner, msg, "Changed by someone else", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(msg, "Changed by someone else", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return r == MessageBoxResult.Yes;
    }

    public const string NotSaved = "Not saved: someone else changed this record. Close and reopen it to see their changes.";
}
