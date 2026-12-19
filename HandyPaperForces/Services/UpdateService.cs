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

        var json = await http.GetStringAsync(LatestReleaseApiUrl);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        var cleanTag = tag.TrimStart('v', 'V');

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
        var exePath = Process.GetCurrentProcess().MainModule!.FileName!;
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

        var batPath = Path.Combine(stagingDir, "apply_update.bat");
        var script = $@"@echo off
:wait
tasklist /fi ""imagename eq {exeName}"" | find /i ""{exeName}"" > nul
if not errorlevel 1 (
    timeout /t 1 /nobreak > nul
    goto wait
)
xcopy ""{extractDir}\*"" ""{installDir}\"" /E /Y /I > nul
start """" ""{exePath}""
";
        File.WriteAllText(batPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = batPath,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true
        });

        System.Windows.Application.Current.Shutdown();
    }
}
