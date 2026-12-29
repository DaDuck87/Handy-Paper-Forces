using System;
using System.IO;
using System.Text.RegularExpressions;

namespace MettleShopManager.Services;

/// <summary>The error-log.txt writer. Entries are scrubbed of personal details before they are
/// written, and the file is rolled over to error-log.old.txt once it passes <see cref="MaxBytes"/>
/// so it can't grow forever.</summary>
public static class ErrorLog
{
    public const long MaxBytes = 1_000_000;
    public const string FileName = "error-log.txt";
    public const string OldFileName = "error-log.old.txt";

    public static void Append(string folder, string entry)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var fi = new FileInfo(path);
            if (fi.Exists && fi.Length > MaxBytes)
                File.Move(path, Path.Combine(folder, OldFileName), overwrite: true);
            File.AppendAllText(path, Scrub(entry) + Environment.NewLine);
        }
        catch { /* logging must never throw */ }
    }

    private static readonly Regex Email = new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex WinUserPath = new(@"(?i)([A-Z]:\\Users\\)[^\\/:*?""<>|\r\n]+", RegexOptions.Compiled);
    private static readonly Regex UnixUserPath = new(@"(/(?:home|Users)/)[^/\s]+", RegexOptions.Compiled);
    private static readonly Regex Secret = new(@"(?i)\b(password|pwd|passwd|token|secret|api[_\-]?key|recovery[_\-]?key)\s*[=:]\s*[^\s;,""']+", RegexOptions.Compiled);
    private static readonly Regex Bearer = new(@"(?i)\bbearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled);
    private static readonly Regex GitHubToken = new(@"\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})\b", RegexOptions.Compiled);
    private static readonly Regex LongNumber = new(@"(?<![\d.])(?:\d[ \-]?){12,18}\d(?![\d.])", RegexOptions.Compiled);

    /// <summary>Removes emails, the Windows/Linux user name in paths, passwords/tokens/keys
    /// and long card- or account-like numbers from text that goes to the log or diagnostics.</summary>
    public static string Scrub(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var s = text;
        try
        {
            var name = Environment.UserName;
            if (!string.IsNullOrWhiteSpace(name) && name.Length > 2)
                s = s.Replace(name, "<user>", StringComparison.OrdinalIgnoreCase);
        }
        catch { }
        s = WinUserPath.Replace(s, "$1<user>");
        s = UnixUserPath.Replace(s, "$1<user>");
        s = Secret.Replace(s, "$1=<hidden>");
        s = Bearer.Replace(s, "Bearer <hidden>");
        s = GitHubToken.Replace(s, "<token>");
        s = Email.Replace(s, "<email>");
        s = LongNumber.Replace(s, "<number>");
        return s;
    }
}
