using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace HandyPaperForces.Services;

/// <summary>Light checks on contact details: warns about an email or phone number that looks
/// mistyped, but never blocks (the user can save it as typed).</summary>
public static class InputCheck
{
    private static readonly Regex EmailRx = new(@"^[^@\s,;]+@[^@\s,;]+\.[A-Za-z]{2,}$", RegexOptions.Compiled);

    public static List<string> Problems(string? email, string? phone)
    {
        var list = new List<string>();
        var e = (email ?? "").Trim();
        if (e.Length > 0 && !e.Split(',', ';').Select(x => x.Trim()).Where(x => x.Length > 0).All(x => EmailRx.IsMatch(x)))
            list.Add($"The email \"{e}\" doesn't look like an email address.");
        var p = (phone ?? "").Trim();
        var digits = p.Count(char.IsDigit);
        if (p.Length > 0 && (digits < 7 || digits > 15))
            list.Add($"The phone number \"{p}\" has {digits} digits.");
        return list;
    }

    /// <summary>True to go ahead and save.</summary>
    public static bool Confirm(string? email, string? phone)
    {
        var probs = Problems(email, phone);
        if (probs.Count == 0) return true;
        return MessageBox.Show(string.Join("\n", probs) + "\n\nSave it anyway?", "Check contact details",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }
}
