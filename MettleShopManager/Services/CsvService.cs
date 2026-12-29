using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MettleShopManager.Services;

/// <summary>Small CSV reader (quoted fields, commas and line breaks inside quotes) for the import buttons.</summary>
public static class CsvService
{
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                if (row.Any(c => c.Trim() != "")) rows.Add(row);
                row = new List<string>();
            }
            else cell.Append(ch);
        }
        row.Add(cell.ToString());
        if (row.Any(c => c.Trim() != "")) rows.Add(row);
        return rows;
    }

    /// <summary>Rows as dictionaries keyed by a normalized field name, using the given header aliases.</summary>
    public static List<Dictionary<string, string>> Records(string path, Dictionary<string, string[]> fields)
    {
        // FileShare.ReadWrite: the CSV can still be open in Excel (which holds it for writing).
        string text;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(fs, detectEncodingFromByteOrderMarks: true))
            text = reader.ReadToEnd();
        var rows = Parse(text.TrimStart('\uFEFF'));
        if (rows.Count < 2) return new();
        static string Norm(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var map = new Dictionary<int, string>();
        for (int i = 0; i < rows[0].Count; i++)
        {
            var h = Norm(rows[0][i]);
            foreach (var (key, aliases) in fields)
                if (aliases.Select(Norm).Contains(h)) { map[i] = key; break; }
        }
        return rows.Skip(1).Select(r =>
        {
            var d = new Dictionary<string, string>();
            foreach (var (i, key) in map) d[key] = i < r.Count ? r[i].Trim() : "";
            return d;
        }).ToList();
    }

    public static string Get(this Dictionary<string, string> r, string key) => r.TryGetValue(key, out var v) ? v : "";

    public static DateTime? Date(string s) =>
        DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out var d) ? d :
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : null;
}

public static class CsvWriter
{
    public static string Field(string? s)
    {
        s ??= "";
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public static string Build(IEnumerable<IEnumerable<string>> rows)
        => string.Join("\r\n", rows.Select(r => string.Join(",", r.Select(Field)))) + "\r\n";
}
