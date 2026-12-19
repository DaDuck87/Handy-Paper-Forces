using System;
using System.IO;
using HandyPaperForces.Data;

namespace HandyPaperForces.Services;

public static class AttachmentFileService
{
    /// <summary>
    /// Copies a user-selected file into the app's data folder under files/estimates/{documentId}/
    /// and returns the path relative to AppDbContext.FilesFolder (what gets stored in the db).
    /// </summary>
    public static string CopyIntoStorage(int documentId, string sourcePath)
    {
        var folder = Path.Combine(AppDbContext.FilesFolder, "estimates", documentId.ToString());
        Directory.CreateDirectory(folder);

        var fileName = Path.GetFileName(sourcePath);
        var destName = $"{Guid.NewGuid():N}_{fileName}";
        var destPath = Path.Combine(folder, destName);

        File.Copy(sourcePath, destPath, overwrite: true);

        return Path.Combine("estimates", documentId.ToString(), destName);
    }

    public static string FullPath(string relativePath) => Path.Combine(AppDbContext.FilesFolder, relativePath);

    public static void Delete(string relativePath)
    {
        var full = FullPath(relativePath);
        if (File.Exists(full)) File.Delete(full);
    }
}
