using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MettleShopManager.Data;

/// <summary>Light checks on contact details (an email or phone number that looks mistyped).</summary>
public static class ContactCheck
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
}
