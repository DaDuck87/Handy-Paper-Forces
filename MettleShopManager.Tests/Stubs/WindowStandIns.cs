// Stand-ins for the few window-only pieces the program's code touches. The real versions live in
// MettleShopManager/ (they show message boxes or need WPF); these behave the same without a screen.
using System.Windows.Input;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services
{
    public static class CurrentSession
    {
        private static User? _currentUser;
        public static User? CurrentUser { get => _currentUser; set { _currentUser = value; ViewAsRole = null; } }
        public static string? ViewAsRole { get; private set; }
        public static void SetViewAs(string? role) { ViewAsRole = CurrentUser?.Role == "Admin" && role != "Admin" ? role : null; PageAccess.Reset(); }
        public static bool IsAdmin => EffectiveRole == "Admin";
        public static string EffectiveRole => ViewAsRole ?? CurrentUser?.Role ?? "";
        /// <summary>Same rule as the real one (role re-read from the database), without the message box.</summary>
        public static bool RequireAdmin(string action, bool quiet = false)
        {
            if (CurrentUser is not User me) return false;
            using var db = new AppDbContext();
            var row = db.Users.Where(u => u.Id == me.Id).Select(u => new { u.Role, u.Active }).FirstOrDefault();
            return row != null && row.Active && row.Role == "Admin";
        }
    }

    public static class EditConflict
    {
        /// <summary>What the "changed by someone else" question would be answered with in a test.</summary>
        public static bool AnswerOverwrite { get; set; }
        public static int Asked { get; set; }

        public static int? CurrentVersion<T>(int? id) where T : class, IVersioned
        {
            if (id is not int i || i == 0) return null;
            using var db = new AppDbContext();
            return db.Set<T>().Where(e => e.Id == i).Select(e => (int?)e.Version).FirstOrDefault();
        }

        public static bool Check(AppDbContext db, IVersioned entity, int? loadedVersion, string what)
        {
            if (entity.Id == 0 || loadedVersion is not int loaded) return true;
            if (entity.Version == loaded || entity.ChangedSession == AppDbContext.SessionId) return true;
            Asked++;
            return AnswerOverwrite;
        }

        public const string NotSaved = "Not saved: someone else changed this record. Close and reopen it to see their changes.";
    }

    public static class InputCheck
    {
        public static List<string> Problems(string? email, string? phone) => ContactCheck.Problems(email, phone);
        public static bool Confirm(string? email, string? phone) => true;
    }
}

namespace MettleShopManager.ViewModels
{
    /// <summary>The real RelayCommand also hooks WPF's CommandManager; the behavior tested here is the same.</summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;
        private bool _running;
        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public RelayCommand(Action execute, Func<bool>? canExecute = null) : this(_ => execute(), canExecute == null ? null : _ => canExecute()) { }
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
        public void Execute(object? parameter)
        {
            if (_running) return;
            _running = true;
            try { _execute(parameter); } finally { _running = false; }
        }
        public void RaiseCanExecuteChanged() { }
    }
}
