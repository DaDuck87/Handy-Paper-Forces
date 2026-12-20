using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HandyPaperForces.ViewModels;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    // ---- Edit-conflict support (see Services.EditConflict) ----
    /// <summary>Version of the record when this editor loaded it (null for a new record).</summary>
    protected int? LoadedVersion { get; set; }

    protected void RememberVersion<T>(int? id) where T : class, HandyPaperForces.Models.IVersioned =>
        LoadedVersion = Services.EditConflict.CurrentVersion<T>(id);

    protected bool VersionOk(HandyPaperForces.Data.AppDbContext db, HandyPaperForces.Models.IVersioned entity, string what) =>
        Services.EditConflict.Check(db, entity, LoadedVersion, what);

    protected void VersionSaved(HandyPaperForces.Models.IVersioned entity) => LoadedVersion = entity.Version;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
