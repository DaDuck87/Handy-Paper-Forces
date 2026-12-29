using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace MettleShopManager.Services;

/// <summary>Light checks on contact details: warns about an email or phone number that looks
/// mistyped, but never blocks (the user can save it as typed).</summary>
public static class InputCheck
{
    public static List<string> Problems(string? email, string? phone) => MettleShopManager.Data.ContactCheck.Problems(email, phone);

    /// <summary>True to go ahead and save.</summary>
    public static bool Confirm(string? email, string? phone)
    {
        var probs = Problems(email, phone);
        if (probs.Count == 0) return true;
        return MessageBox.Show(string.Join("\n", probs) + "\n\nSave it anyway?", "Check contact details",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }
}
