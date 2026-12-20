using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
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
    private const string Owner = "DaDuck87";
    private const string Repo = "Handy-Paper-Forces";
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/" + Owner + "/" + Repo + "/releases/latest";

    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string Notes { get; set; } = "";
        /// <summary>SHA-256 of the zip as published by GitHub for the release asset (lower-case hex).</summary>
        public string Sha256 { get; set; } = "";
        public long Size { get; set; }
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

    // ---- Updater state, kept per Windows user (not in the shared data folder) ----
    /// <summary>%LOCALAPPDATA%\HandyPaperForces\updater: the previous version's copy and the start-up markers.</summary>
    public static string StateFolder
    {
        get
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandyPaperForces", "updater");
            Directory.CreateDirectory(f);
            return f;
        }
    }
    public static string PreviousVersionFolder => Path.Combine(StateFolder, "previous-version");
    private static string StartedOkFile => Path.Combine(StateFolder, "started-ok.txt");
    private static string FailedFile => Path.Combine(StateFolder, "update-failed.txt");

    /// <summary>Called once the program has opened (and if needed upgraded) its database. The update helper
    /// waits for this; if the new version closes without it, or ~5 minutes pass, it puts the previous version back.</summary>
    public static void ConfirmStarted()
    {
        try { File.WriteAllText(StartedOkFile, CurrentVersion); } catch { }
    }

    /// <summary>If the last update was undone, the version that failed and whether it never got as far as
    /// installing (the safety copy of the current version couldn't be made). Clears the note.</summary>
    public static (string Version, bool NotInstalled)? TakeFailedUpdateNote()
    {
        try
        {
            if (!File.Exists(FailedFile)) return null;
            var parts = File.ReadAllText(FailedFile).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            File.Delete(FailedFile);
            return (parts.Length > 0 ? parts[0] : "?", parts.Length > 1 && parts[1] == "nocopy");
        }
        catch { return null; }
    }

    /// <summary>Removes downloaded update files left in the temp folder by earlier updates.</summary>
    public static void CleanupOldDownloads()
    {
        try
        {
            foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "HandyPaperForces_Update_*"))
                if (Directory.GetLastWriteTime(d) < DateTime.Now.AddHours(-1))
                    try { Directory.Delete(d, true); } catch { }
        }
        catch { }
    }

    /// <summary>Only release files from this program's own GitHub releases are accepted.</summary>
    public static bool IsTrustedDownloadUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
        return u.Scheme == Uri.UriSchemeHttps
               && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
               && u.AbsolutePath.StartsWith($"/{Owner}/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase)
               && u.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"sha256:abc..." from GitHub's asset digest -> "abc..." (or "" if missing/not SHA-256).</summary>
    public static string ParseDigest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest)) return "";
        var d = digest.Trim();
        if (!d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return "";
        var hex = d[7..].Trim().ToLowerInvariant();
        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? hex : "";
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
        return ParseRelease(json, CurrentVersion);
    }

    /// <summary>Reads GitHub's "latest release" answer. Null when there is nothing newer (or nothing usable).</summary>
    public static UpdateInfo? ParseRelease(string json, string currentVersion)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("draft", out var dr) && dr.ValueKind == JsonValueKind.True) return null;
        if (root.TryGetProperty("prerelease", out var pr) && pr.ValueKind == JsonValueKind.True) return null;

        var tag = root.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
        var notes = root.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() ?? "" : "";
        var cleanTag = tag.TrimStart('v', 'V').Split('-', ' ')[0];

        string? assetUrl = null, digest = null;
        long size = 0;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                assetUrl = asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                digest = asset.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString() : null;
                size = asset.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var l) ? l : 0;
                break;
            }
        }

        // A mistyped tag (e.g. "v.017.0") shouldn't hide an update: fall back to the version in the zip's name.
        if (!Version.TryParse(cleanTag, out _) && assetUrl != null)
        {
            var m = System.Text.RegularExpressions.Regex.Match(Uri.UnescapeDataString(assetUrl), @"v?(\d+\.\d+\.\d+)");
            if (m.Success) cleanTag = m.Groups[1].Value;
        }
        if (assetUrl == null || string.IsNullOrWhiteSpace(cleanTag) || !Version.TryParse(cleanTag, out _)) return null;
        if (!IsNewer(cleanTag, currentVersion)) return null;

        return new UpdateInfo { Version = cleanTag, DownloadUrl = assetUrl, Notes = notes, Sha256 = ParseDigest(digest), Size = size };
    }

    public static bool IsNewer(string latest, string current)
    {
        if (Version.TryParse(latest, out var vLatest) && Version.TryParse(current, out var vCurrent))
            return vLatest > vCurrent;
        return false; // can't compare safely: never offer it
    }

    /// <summary>Checks a downloaded zip against the release. Returns null when it's genuine, or the reason it isn't.</summary>
    public static string? VerifyDownload(string zipPath, UpdateInfo info)
    {
        if (string.IsNullOrEmpty(info.Sha256))
            return "GitHub didn't publish a fingerprint (SHA-256) for this download, so it can't be confirmed as genuine.";
        var len = new FileInfo(zipPath).Length;
        if (info.Size > 0 && len != info.Size)
            return $"The download is the wrong size ({len:N0} bytes, expected {info.Size:N0}). It may have been cut off.";
        string actual;
        using (var fs = File.OpenRead(zipPath))
            actual = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(actual), System.Text.Encoding.ASCII.GetBytes(info.Sha256)))
            return "The download's fingerprint (SHA-256) doesn't match the one GitHub published for this release. It may be damaged or tampered with.";
        return null;
    }

    /// <summary>The new program's own version stamp must match the release it came from.</summary>
    public static string? VerifyProgram(string exePath, string expectedVersion)
    {
        try
        {
            var fv = FileVersionInfo.GetVersionInfo(exePath);
            var have = $"{fv.FileMajorPart}.{fv.FileMinorPart}.{fv.FileBuildPart}";
            if (fv.FileMajorPart == 0 && fv.FileMinorPart == 0 && fv.FileBuildPart == 0 && !string.IsNullOrEmpty(fv.ProductVersion))
                have = fv.ProductVersion.Split('+', '-')[0];
            if (!Version.TryParse(have, out var h) || !Version.TryParse(expectedVersion, out var e) ||
                h.Major != e.Major || h.Minor != e.Minor || h.Build != e.Build)
                return $"The program in the download says it is v{have}, but the release is v{expectedVersion}.";
            return null;
        }
        catch (Exception ex) { return "The program in the download couldn't be checked: " + ex.Message; }
    }

    /// <summary>Downloads, checks and stages the update, then shuts the app down so the helper script can
    /// copy it in. The helper first copies the current version aside; if the new version doesn't confirm it
    /// opened (it closes first, ~5 minutes pass, or the copy fails), it puts the previous version back and reopens it.
    /// Does not return under success.</summary>
    public static async Task DownloadAndInstallAsync(UpdateInfo info)
    {
        if (!IsTrustedDownloadUrl(info.DownloadUrl))
            throw new InvalidOperationException("The update's download address isn't one of this program's GitHub releases, so it wasn't used.");

        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName!;
        var pid = Environment.ProcessId;
        var exeName = Path.GetFileName(exePath);

        var stagingDir = Path.Combine(Path.GetTempPath(), "HandyPaperForces_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDir);
        var zipPath = Path.Combine(stagingDir, "update.zip");
        var extractDir = Path.Combine(stagingDir, "extracted");

        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("HandyPaperForces-Updater");
            using var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(zipPath);
            await src.CopyToAsync(dst);
        }

        // 1. Genuine? (fingerprint and size published by GitHub for this exact release file)
        if (VerifyDownload(zipPath, info) is string bad)
        {
            try { Directory.Delete(stagingDir, true); } catch { }
            throw new InvalidOperationException(bad + "\n\nNothing was installed; you're still on v" + CurrentVersion + ".");
        }

        ZipFile.ExtractToDirectory(zipPath, extractDir); // refuses entries that would land outside the folder

        // If the zip holds everything inside one top-level folder (e.g. "publish-win\"),
        // copy from inside that folder so the files land directly over the app.
        var sourceDir = extractDir;
        while (!Directory.GetFiles(sourceDir).Any() && Directory.GetDirectories(sourceDir).Length == 1)
            sourceDir = Directory.GetDirectories(sourceDir)[0];
        var newExe = Path.Combine(sourceDir, exeName);
        if (!File.Exists(newExe))
            throw new InvalidOperationException("The downloaded update doesn't contain " + exeName + ". Nothing was installed.");
        // 2. Is the program inside really the version being installed?
        if (VerifyProgram(newExe, info.Version) is string wrong)
            throw new InvalidOperationException(wrong + " Nothing was installed.");

        // Installed somewhere that needs admin rights (e.g. Program Files)? Then the copy step
        // runs elevated (Windows asks once), and the program is relaunched as the normal user.
        var needsAdmin = !CanWrite(installDir);
        var relaunch = needsAdmin ? $@"explorer.exe ""{exePath}""" : $@"start """" ""{exePath}""";

        var prevDir = PreviousVersionFolder;
        var okFile = StartedOkFile;
        var failFile = FailedFile;
        try { File.Delete(okFile); } catch { }
        var psExe = exePath.Replace("'", "''");

        var batPath = Path.Combine(stagingDir, "apply_update.bat");
        // Waits for *this* process (by id, so another open copy can't stall it forever) to exit.
        // chcp 65001: the script is written as UTF-8, so folder names with accents still work.
        // ping is used as the delay because timeout.exe fails when the window has no console input.
        // Rollback stops only the copy running from this install folder (by its full path).
        var script = BuildScript(pid, prevDir, installDir, sourceDir, okFile, failFile, exeName, psExe, relaunch, info.Version);
        File.WriteAllText(batPath, script, new System.Text.UTF8Encoding(false));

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

    /// <summary>The helper script that swaps the files once this process has exited (see DownloadAndInstallAsync).</summary>
    public static string BuildScript(int pid, string prevDir, string installDir, string sourceDir, string okFile, string failFile,
        string exeName, string psExe, string relaunch, string version)
    {
        return $@"@echo off
chcp 65001 > nul
:wait
tasklist /fi ""PID eq {pid}"" | find "" {pid} "" > nul
if not errorlevel 1 (
    ping -n 2 127.0.0.1 > nul
    goto wait
)
rem ---- keep a copy of the current version ----
if exist ""{prevDir}"" rmdir /s /q ""{prevDir}""
mkdir ""{prevDir}""
xcopy ""{installDir}\*"" ""{prevDir}\"" /E /Y /I /Q > nul
if errorlevel 1 goto nocopy
rem ---- install the new version ----
if exist ""{okFile}"" del ""{okFile}""
xcopy ""{sourceDir}\*"" ""{installDir}\"" /E /Y /I /Q > nul
if errorlevel 1 goto rollback
{relaunch}
rem ---- wait for the new version to say it opened: up to ~5 minutes (the first start after an
rem ---- update makes a backup), but undo at once if it closes without saying so ----
set /a n=0
:check
if exist ""{okFile}"" goto done
set /a n+=1
if %n% geq 300 goto rollback
if %n% geq 15 (
    tasklist /fi ""IMAGENAME eq {exeName}"" | find /i ""{exeName}"" > nul
    if errorlevel 1 goto rollback
)
ping -n 2 127.0.0.1 > nul
goto check
:rollback
powershell -NoProfile -NonInteractive -Command ""Get-Process -ErrorAction SilentlyContinue | Where-Object {{ $_.Path -eq '{psExe}' }} | Stop-Process -Force"" > nul 2>&1
ping -n 3 127.0.0.1 > nul
xcopy ""{prevDir}\*"" ""{installDir}\"" /E /Y /I /Q > nul
> ""{failFile}"" echo {version}
{relaunch}
goto end
:nocopy
> ""{failFile}"" echo {version} nocopy
{relaunch}
goto end
:done
:end
";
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
