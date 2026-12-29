using System;
using System.IO;
using MettleShopManager.Data;

namespace MettleShopManager.Services;

public static class AttachmentFileService
{
    /// <summary>
    /// Copies a user-selected file into the app's data folder under files/{category}/{ownerId}/
    /// and returns the path relative to AppDbContext.FilesFolder (what gets stored in the db).
    /// </summary>
    public static string CopyIntoStorage(string category, int ownerId, string sourcePath)
    {
        var folder = Path.Combine(AppDbContext.FilesFolder, category, ownerId.ToString());
        Directory.CreateDirectory(folder);

        var fileName = Path.GetFileName(sourcePath);
        var destName = $"{Guid.NewGuid():N}_{fileName}";
        var destPath = Path.Combine(folder, destName);

        File.Copy(sourcePath, destPath, overwrite: true);

        return Path.Combine(category, ownerId.ToString(), destName);
    }

    /// <summary>Copies a file into an organized folder (e.g. the project's Drawings folder), keeping its name
    /// ("name (2).pdf" if that name is taken). Returns the path relative to the files folder.</summary>
    public static string CopyIntoFolder(string folder, string sourcePath)
    {
        Directory.CreateDirectory(folder);
        var name = Path.GetFileNameWithoutExtension(sourcePath);
        var ext = Path.GetExtension(sourcePath);
        var dest = Path.Combine(folder, name + ext);
        for (int n = 2; File.Exists(dest); n++) dest = Path.Combine(folder, $"{name} ({n}){ext}");
        File.Copy(sourcePath, dest);
        return Path.GetRelativePath(AppDbContext.FilesFolder, dest);
    }

    // Backwards-compatible overload for the Estimate attachments added in the Core Documents round.
    public static string CopyIntoStorage(int documentId, string sourcePath)
        => CopyIntoStorage("estimates", documentId, sourcePath);

    public static string FullPath(string relativePath) => Path.Combine(AppDbContext.FilesFolder, relativePath);

    /// <summary>True when a stored path really points inside the files folder (a damaged or edited
    /// database could hold "..\..\" paths pointing anywhere on the PC).</summary>
    public static bool IsInsideStorage(string relativePath)
    {
        try
        {
            var root = Path.GetFullPath(AppDbContext.FilesFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(FullPath(relativePath));
            return full.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch { return false; }
    }

    /// <summary>Deletes a stored attachment. Paths that lead outside the files folder are ignored.</summary>
    public static void Delete(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || !IsInsideStorage(relativePath)) return;
        var full = FullPath(relativePath);
        if (File.Exists(full)) File.Delete(full);
    }
}
