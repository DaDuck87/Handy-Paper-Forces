using System;
using System.IO;
using HandyPaperForces.Data;

namespace HandyPaperForces.Services;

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

    // Backwards-compatible overload for the Estimate attachments added in the Core Documents round.
    public static string CopyIntoStorage(int documentId, string sourcePath)
        => CopyIntoStorage("estimates", documentId, sourcePath);

    public static string FullPath(string relativePath) => Path.Combine(AppDbContext.FilesFolder, relativePath);

    public static void Delete(string relativePath)
    {
        var full = FullPath(relativePath);
        if (File.Exists(full)) File.Delete(full);
    }
}
