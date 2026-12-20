using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace HandyPaperForces.Services;

/// <summary>
/// Checks GitHub Releases for the HandyPaperForces repo for a newer build than the one
/// currently running, and can download + install it. "Installing" means: download the
/// release's zip asset, extract it, write a tiny batch script that waits for this process to
/// exit, copies the new files over the current install folder, and relaunches the app -- a
/// running .exe can't overwrite itself, so a short-lived helper script does that part after
/// this process shuts down.
/// </summary>
public static class UpdateService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/DaDuck87/Handy-Paper-Forces/releases/latest";

    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string Notes { get; set; } = "";
    }

    /// <summary>The version baked into this build (from the csproj &lt;Version&gt;).</summary>
    public static string CurrentVersion
    {
        get
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>Returns the newer release's info, or null if we're already on the latest
    /// version (or the check itself failed -- e.g. no internet).</summary>
    public static async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("HandyPaperForces-Updater");
        http.Timeout = TimeSpan.FromSeconds(15);

        using var resp = await http.GetAsync(LatestReleaseApiUrl);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new InvalidOperationException("No published update was found on GitHub yet.");
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"GitHub didn't answer normally ({(int)resp.StatusCode}). Check your internet connection and try again.");
        var json = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        var cleanTag = tag.TrimStart('v', 'V').Split('-', ' ')[0];

        string? assetUrl = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    assetUrl = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    break;
                }
            }
        }

        // A mistyped tag (e.g. "v.017.0") shouldn't hide an update: fall back to the version in the zip's name.
        if (!Version.TryParse(cleanTag, out _) && assetUrl != null)
        {
            var m = System.Text.RegularExpressions.Regex.Match(Uri.UnescapeDataString(assetUrl), @"v?(\d+\.\d+\.\d+)");
            if (m.Success) cleanTag = m.Groups[1].Value;
        }
        if (assetUrl == null || string.IsNullOrWhiteSpace(cleanTag)) return null;
        if (!IsNewer(cleanTag, CurrentVersion)) return null;

        return new UpdateInfo { Version = cleanTag, DownloadUrl = assetUrl, Notes = notes };
    }

    private static bool IsNewer(string latest, string current)
    {
        if (Version.TryParse(latest, out var vLatest) && Version.TryParse(current, out var vCurrent))
            return vLatest > vCurrent;
        return string.CompareOrdinal(latest, current) > 0;
    }

    /// <summary>Downloads and stages the update, then shuts the app down so the staged helper
    /// script can finish replacing the install and relaunch. Does not return under success.</summary>
    public static async Task DownloadAndInstallAsync(UpdateInfo info)
    {
        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName!;
        var pid = Environment.ProcessId;
        var exeName = Path.GetFileName(exePath);

        var stagingDir = Path.Combine(Path.GetTempPath(), "HandyPaperForces_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDir);
        var zipPath = Path.Combine(stagingDir, "update.zip");
        var extractDir = Path.Combine(stagingDir, "extracted");

        using (var http = new HttpClient())
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("HandyPaperForces-Updater");
            var bytes = await http.GetByteArrayAsync(info.DownloadUrl);
            await File.WriteAllBytesAsync(zipPath, bytes);
        }

        ZipFile.ExtractToDirectory(zipPath, extractDir);

        // If the zip holds everything inside one top-level folder (e.g. "publish-win\"),
        // copy from inside that folder so the files land directly over the app.
        var sourceDir = extractDir;
        while (!Directory.GetFiles(sourceDir).Any() && Directory.GetDirectories(sourceDir).Length == 1)
            sourceDir = Directory.GetDirectories(sourceDir)[0];
        if (!File.Exists(Path.Combine(sourceDir, exeName)))
            throw new InvalidOperationException("The downloaded update doesn't contain " + exeName + ".");

        // Installed somewhere that needs admin rights (e.g. Program Files)? Then the copy step
        // runs elevated (Windows asks once), and the program is relaunched as the normal user.
        var needsAdmin = !CanWrite(installDir);
        var relaunch = needsAdmin ? $@"explorer.exe ""{exePath}""" : $@"start """" ""{exePath}""";

        var batPath = Path.Combine(stagingDir, "apply_update.bat");
        // Waits for *this* process (by id, so another open copy can't stall it forever) to exit.
        // chcp 65001: the script is written as UTF-8, so folder names with accents still work.
        // ping is used as the delay because timeout.exe fails when the window has no console input.
        var script = $@"@echo off
chcp 65001 > nul
:wait
tasklist /fi ""PID eq {pid}"" | find "" {pid} "" > nul
if not errorlevel 1 (
    ping -n 2 127.0.0.1 > nul
    goto wait
)
xcopy ""{sourceDir}\*"" ""{installDir}\"" /E /Y /I > nul
{relaunch}
";
        File.WriteAllText(batPath, script);

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = batPath,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                Verb = needsAdmin ? "runas" : "",
            });
        }
        catch (System.ComponentModel.Win32Exception) when (needsAdmin)
        {
            throw new InvalidOperationException("The update needs administrator permission to install into " + installDir +
                ". It wasn't given, so nothing was changed. Try again and choose Yes, or move the program to a folder you own (e.g. Documents).");
        }

        System.Windows.Application.Current.Shutdown();
    }

    private static bool CanWrite(string folder)
    {
        try
        {
            var probe = Path.Combine(folder, ".hpf-write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}
