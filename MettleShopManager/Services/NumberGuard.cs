using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MettleShopManager.Services;

/// <summary>
/// A new record's number is picked when its window opens. If another window saved a record
/// with that number in the meantime, the new record takes the next free number instead,
/// and the user is told.
/// </summary>
public static class NumberGuard
{
    public static int Free(int wanted, IEnumerable<int> taken, string label)
    {
        var used = taken.ToHashSet();
        if (!used.Contains(wanted)) return wanted;
        var next = MettleShopManager.Data.DocNumbers.Next(used);
        if (next <= wanted && !used.Contains(wanted + 1)) next = wanted + 1;
        MessageBox.Show($"{label} #{wanted} was already used by another record saved while this one was open, so this one was saved as #{next}.",
            label + " number", MessageBoxButton.OK, MessageBoxImage.Information);
        return next;
    }
}
