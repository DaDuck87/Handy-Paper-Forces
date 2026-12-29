using System;
using System.IO;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Services;

/// <summary>
/// Saves files so a failure part-way through (full disk, network drop, file locked) never leaves a
/// broken file behind: the content is written to a temporary file next to the target and only
/// swapped in once it is complete. Text is written as UTF-8 with the byte-order mark by default,
/// which Excel needs to show accents and symbols in CSV files correctly.
/// </summary>
public static class SafeFile
{
    public static void Write(string path, Action<string> writeTemp)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var temp = Path.Combine(dir, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            writeTemp(temp);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    public static void WriteText(string path, string content, bool bom = true) =>
        Write(path, t => File.WriteAllText(t, content, new UTF8Encoding(bom)));

    public static void GeneratePdfSafely(this IDocument document, string path) =>
        Write(path, t => document.GeneratePdf(t));
}
