using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace HandyPaperForces.Services;

/// <summary>
/// Checks GitHub Releases for a newer build than the one running, and installs it. A running .exe can't
/// replace itself, so a short-lived helper script does that part. Everything slow (download, checks,
/// unpacking, copying next to the installed files, a first test start) happens while the program is still
/// open; once it closes, the helper only renames the files into place and opens the program again.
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
    /// <summary>What the last update did and when, step by step (also in the diagnostics file).</summary>
    public static string UpdateLogFile => Path.Combine(StateFolder, "update-log.txt");

    /// <summary>True on the first start after an update (the helper removes the "started" note before it
    /// opens the new version). The first windows then come to the front.</summary>
    public static bool JustUpdated { get; private set; }

    /// <summary>True from the moment an updated program starts until ConfirmStarted.</summary>
    public static bool FinishingUpdate
    {
        get { try { return File.Exists(UpdateLogFile) && !File.Exists(StartedOkFile); } catch { return false; } }
    }

    /// <summary>True until TakeFailedUpdateNote: the last update was undone, and this is the previous version again.</summary>
    public static bool UpdateWasUndone { get { try { return File.Exists(FailedFile); } catch { return false; } } }

    /// <summary>Started with this, the program only proves that it can start, and exits. The updater of the
    /// installed version runs the new version this way before it installs it, so every version must support it.</summary>
    public const string StartCheckArgument = "--update-check";

    /// <summary>Called once the program has opened (and if needed upgraded) its database. The update helper
    /// waits for this; if the new version closes without it, or ~5 minutes pass, it puts the previous version back.</summary>
    public static void ConfirmStarted()
    {
        try
        {
            JustUpdated = FinishingUpdate;
            File.WriteAllText(StartedOkFile, CurrentVersion);
        }
        catch { }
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
            // Up to v0.41.3 the previous version was kept here; now it is next to the installed files.
            if (Directory.Exists(PreviousVersionFolder)) Task.Run(() => { try { Directory.Delete(PreviousVersionFolder, true); } catch { } });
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

    /// <summary>Where the update is (0-100) and what it is doing.</summary>
    public readonly record struct UpdateProgress(double Percent, string Step);

    /// <summary>An update that is ready to go in: only the restart is left.</summary>
    public sealed class PreparedUpdate
    {
        internal string GoFile = "", CancelFile = "";
        /// <summary>Closes the program; the waiting helper swaps the files and opens it again.</summary>
        public void Restart()
        {
            File.WriteAllText(GoFile, "go");
            AppLifetime.ShutdownForUpdate();
        }
        /// <summary>Leaves the installed version as it is.</summary>
        public void Cancel() { try { File.WriteAllText(CancelFile, "cancel"); } catch { } }
    }

    /// <summary>Does everything that can be done while the program is open: downloads and checks the update,
    /// has the helper script copy it next to the installed files, and test-starts it there. The installed
    /// version isn't touched until PreparedUpdate.Restart. Throws (with nothing installed) if any step fails.</summary>
    public static async Task<PreparedUpdate> PrepareAsync(UpdateInfo info, IProgress<UpdateProgress>? progress, CancellationToken cancel)
    {
        void Report(double percent, string step) => progress?.Report(new UpdateProgress(percent, step));

        if (!IsTrustedDownloadUrl(info.DownloadUrl))
            throw new InvalidOperationException("The update's download address isn't one of this program's GitHub releases, so it wasn't used.");

        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName!;
        var exeName = Path.GetFileName(exePath);

        var stagingDir = Path.Combine(Path.GetTempPath(), "HandyPaperForces_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDir);
        var files = new HelperFiles(installDir, stagingDir);
        var prepared = new PreparedUpdate { GoFile = files.Go, CancelFile = files.Cancel };
        var helperStarted = false;
        try
        {
            // 1. Download (0-55%)
            var zipPath = Path.Combine(stagingDir, "update.zip");
            Report(0, "Downloading...");
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("HandyPaperForces-Updater");
                using var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel);
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? info.Size;
                await using var src = await resp.Content.ReadAsStreamAsync(cancel);
                await using var dst = File.Create(zipPath);
                var buffer = new byte[256 * 1024];
                long done = 0;
                for (int n; (n = await src.ReadAsync(buffer, cancel)) > 0;)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), cancel);
                    done += n;
                    if (total > 0)
                        Report(55.0 * Math.Min(1, (double)done / total), $"Downloading... {done / 1048576.0:0} of {total / 1048576.0:0} MB");
                }
            }

            // 2. Genuine? (fingerprint and size published by GitHub for this exact release file)
            Report(55, "Checking the download is genuine...");
            if (await Task.Run(() => VerifyDownload(zipPath, info), cancel) is string bad)
                throw new InvalidOperationException(bad);

            // 3. Unpack (58-70%)
            var extractDir = Path.Combine(stagingDir, "extracted");
            long unpackedSize;
            using (var zip = ZipFile.OpenRead(zipPath)) unpackedSize = zip.Entries.Sum(x => x.Length);
            // (ExtractToDirectory refuses entries that would land outside the folder.)
            await WithFolderProgress(Task.Run(() => ZipFile.ExtractToDirectory(zipPath, extractDir), CancellationToken.None),
                extractDir, unpackedSize, f => Report(58 + 12 * f, "Unpacking..."), cancel);

            // If the zip holds everything inside one top-level folder (e.g. "publish-win\"),
            // copy from inside that folder so the files land directly over the app.
            var sourceDir = extractDir;
            while (!Directory.GetFiles(sourceDir).Any() && Directory.GetDirectories(sourceDir).Length == 1)
                sourceDir = Directory.GetDirectories(sourceDir)[0];
            var newExe = Path.Combine(sourceDir, exeName);
            if (!File.Exists(newExe))
                throw new InvalidOperationException("The downloaded update doesn't contain " + exeName + ".");
            // Is the program inside really the version being installed?
            if (VerifyProgram(newExe, info.Version) is string wrong)
                throw new InvalidOperationException(wrong);

            // 4. The helper copies it next to the installed files (70-82%). On the same drive, so that swapping
            // it in after the program closes only takes renames.
            // Installed somewhere that needs admin rights (e.g. Program Files)? Then the helper
            // runs elevated (Windows asks once), and the program is relaunched as the normal user.
            var needsAdmin = !CanWrite(installDir);
            Report(70, needsAdmin ? "Copying the new files. Windows may ask for permission..." : "Copying the new files...");
            var relaunch = needsAdmin ? $@"explorer.exe ""{exePath}""" : $@"start """" /d ""{installDir}"" ""{exePath}""";
            var batPath = Path.Combine(stagingDir, "apply_update.bat");
            File.WriteAllText(batPath, BuildScript(Environment.ProcessId, installDir, sourceDir, exeName, relaunch, info.Version, files),
                new System.Text.UTF8Encoding(false));
            cancel.ThrowIfCancellationRequested();
            Process? helper;
            try
            {
                helper = Process.Start(new ProcessStartInfo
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
                    ", and it wasn't given. Try again and choose Yes, or move the program to a folder you own (e.g. Documents).");
            }
            helperStarted = true;
            await WithFolderProgress(WaitForHelper(files, helper, cancel), files.New, FolderSize(sourceDir),
                f => Report(70 + 12 * f, "Copying the new files..."), cancel);

            // 5. Start the new version once without opening it (82-99%). This proves it runs on this PC, and gets
            // the virus scan of a program Windows hasn't seen before out of the way while this one is still open.
            var clock = Stopwatch.StartNew();
            var check = TestStart(Path.Combine(files.New, exeName), cancel);
            while (await Task.WhenAny(check, Task.Delay(250, CancellationToken.None)) != check)
                Report(82 + 17 * (1 - Math.Exp(-clock.Elapsed.TotalSeconds / 20)), "Checking that the new version starts. Windows may scan it first...");
            await check;
            cancel.ThrowIfCancellationRequested();
            return prepared;
        }
        catch
        {
            // The helper tidies up what it copied; otherwise the downloaded files go here (or at a later start).
            if (helperStarted) prepared.Cancel();
            else try { Directory.Delete(stagingDir, true); } catch { }
            throw;
        }
    }

    /// <summary>Waits until the helper has copied the new files (it then waits for the program to close).</summary>
    private static async Task WaitForHelper(HelperFiles files, Process? helper, CancellationToken cancel)
    {
        var clock = Stopwatch.StartNew();
        while (!File.Exists(files.Ready))
        {
            await Task.Delay(200, cancel);
            if (File.Exists(files.Failed))
                throw new InvalidOperationException("The new files couldn't be copied into the program's folder. Is the disk full?");
            bool gone;
            try { gone = helper is { HasExited: true }; } catch { gone = false; } // an elevated helper can't be asked
            if ((gone && !File.Exists(files.Ready) && !File.Exists(files.Failed)) || clock.Elapsed > TimeSpan.FromMinutes(15))
                throw new InvalidOperationException("The update helper stopped before it was finished.");
        }
    }

    /// <summary>Runs the new version with StartCheckArgument; throws if it can't start.</summary>
    private static async Task TestStart(string exe, CancellationToken cancel)
    {
        Process p;
        try
        {
            p = await Task.Run(() => Process.Start(new ProcessStartInfo(exe, StartCheckArgument)
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)! })!, CancellationToken.None);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException("Windows wouldn't start the new version: " + ex.Message);
        }
        using (p)
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
        {
            limit.CancelAfter(TimeSpan.FromMinutes(5));
            try { await p.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException)
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
                cancel.ThrowIfCancellationRequested();
                throw new InvalidOperationException("The new version didn't start within 5 minutes.");
            }
            if (p.ExitCode != 0)
                throw new InvalidOperationException($"The new version doesn't start on this PC (code {p.ExitCode}).");
        }
    }

    /// <summary>Reports how much of <paramref name="total"/> has arrived in a folder while something fills it.</summary>
    private static async Task WithFolderProgress(Task work, string folder, long total, Action<double> report, CancellationToken cancel)
    {
        while (await Task.WhenAny(work, Task.Delay(200, CancellationToken.None)) != work)
            report(total > 0 ? Math.Min(1, (double)FolderSize(folder) / total) : 0);
        await work;
        cancel.ThrowIfCancellationRequested();
        report(1);
    }

    private static long FolderSize(string folder)
    {
        try { return Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; }
        catch { return 0; }
    }

    /// <summary>GitHub's release notes without the Markdown marks, for showing in a plain text box.</summary>
    public static string PlainNotes(string notes)
    {
        var lines = notes.ReplaceLineEndings("\n").Split('\n')
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l, @"^\s*#+\s*", ""))
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l, @"^(\s*)[-*]\s+", "$1\u2022 "))
            .Select(l => l.Replace("**", "").Replace("`", ""));
        return string.Join(Environment.NewLine, lines).Trim();
    }

    /// <summary>The folders and marker files the program and its helper script share.</summary>
    public sealed class HelperFiles
    {
        public HelperFiles(string installDir, string stagingDir)
            : this(installDir, stagingDir, StartedOkFile, FailedFile, UpdateLogFile) { }
        public HelperFiles(string installDir, string stagingDir, string startedOk, string undone, string log)
        {
            New = Path.Combine(installDir, "update-new"); Old = Path.Combine(installDir, "previous-version");
            Ready = Path.Combine(stagingDir, "ready.txt"); Failed = Path.Combine(stagingDir, "failed.txt");
            Go = Path.Combine(stagingDir, "go.txt"); Cancel = Path.Combine(stagingDir, "cancel.txt");
            StartedOk = startedOk; Undone = undone; Log = log;
        }
        public string New, Old, Ready, Failed, Go, Cancel, StartedOk, Undone, Log;
    }

    /// <summary>The helper script (see PrepareAsync). It must have Windows (CRLF) line endings: cmd.exe can fail
    /// to find goto labels without them. chcp 65001: it is written as UTF-8, so folder names with accents work.
    /// It waits for *this* process by id, so another open copy can't stall it. ping is the delay because
    /// timeout.exe fails when the window has no console input. An undo stops only the copy running from this
    /// install folder (by its full path).</summary>
    public static string BuildScript(int pid, string installDir, string sourceDir, string exeName, string relaunch, string version, HelperFiles f)
    {
        var exePath = installDir + "\\" + exeName;
        var psExe = exePath.Replace("'", "''");
        return $@"@echo off
chcp 65001 > nul
> ""{f.Log}"" echo %date% %time% Update to v{version}: copying the new files (the program is still open)
if exist ""{f.New}"" rmdir /s /q ""{f.New}""
xcopy ""{sourceDir}\*"" ""{f.New}\"" /E /Y /I /Q > nul
if errorlevel 1 goto nocopy
>> ""{f.Log}"" echo %date% %time% Copied. Test-starting the new version
> ""{f.Ready}"" echo ready
rem ---- wait for the program to finish its checks and close. Unsaved changes were asked about before
rem ---- the update started, so a program still open a minute after that is stuck and is stopped ----
set /a w=0
:wait
if exist ""{f.Cancel}"" goto cancelled
tasklist /fi ""PID eq {pid}"" /fi ""IMAGENAME eq {exeName}"" | find "" {pid} "" > nul
if errorlevel 1 goto closed
if exist ""{f.Go}"" set /a w+=1
if %w% equ 60 (
    >> ""{f.Log}"" echo %date% %time% Still open after a minute: stopping it
    taskkill /f /pid {pid} > nul 2>&1
)
if %w% geq 90 goto stuck
ping -n 2 127.0.0.1 > nul
goto wait
:closed
if not exist ""{f.Go}"" goto cancelled
rem ---- swap the files: renames only, the previous version stays in its own folder ----
>> ""{f.Log}"" echo %date% %time% Closed. Swapping the files
if exist ""{f.StartedOk}"" del ""{f.StartedOk}""
if exist ""{f.Old}"" rmdir /s /q ""{f.Old}""
mkdir ""{f.Old}""
for %%F in (""{f.New}\*"") do call :swap ""%%~nxF"" || goto rollback
for /d %%F in (""{f.New}\*"") do call :swap ""%%~nxF"" || goto rollback
>> ""{f.Log}"" echo %date% %time% Swapped. Opening the new version
{relaunch}
rem ---- wait for the new version to say it opened: up to ~5 minutes (the first start after an
rem ---- update may make a backup). If it isn't running, try once more to open it, then undo ----
set /a n=0
:check
if exist ""{f.StartedOk}"" goto done
set /a n+=1
if %n% geq 300 goto rollback
if %n% neq 15 if %n% lss 30 goto pause
tasklist /fi ""IMAGENAME eq {exeName}"" | find /i ""{exeName}"" > nul
if not errorlevel 1 goto pause
if %n% geq 30 goto rollback
>> ""{f.Log}"" echo %date% %time% Not running yet. Opening it again
explorer.exe ""{exePath}""
:pause
ping -n 2 127.0.0.1 > nul
goto check
:rollback
>> ""{f.Log}"" echo %date% %time% The new version didn't install or open. Putting the previous one back
powershell -NoProfile -NonInteractive -Command ""Get-Process -ErrorAction SilentlyContinue | Where-Object {{ $_.Path -eq '{psExe}' }} | Stop-Process -Force"" > nul 2>&1
ping -n 3 127.0.0.1 > nul
for %%F in (""{f.Old}\*"") do call :restore ""%%~nxF""
for /d %%F in (""{f.Old}\*"") do call :restore ""%%~nxF""
> ""{f.Undone}"" echo {version}
{relaunch}
>> ""{f.Log}"" echo %date% %time% Previous version opened
goto tidy
:nocopy
>> ""{f.Log}"" echo %date% %time% The new files couldn't be copied. Nothing was installed
> ""{f.Failed}"" echo failed
goto tidy
:cancelled
>> ""{f.Log}"" echo %date% %time% Stopped before the restart. Nothing was installed
goto tidy
:stuck
>> ""{f.Log}"" echo %date% %time% The program couldn't be closed. Nothing was installed
goto tidy
:done
>> ""{f.Log}"" echo %date% %time% The new version opened
:tidy
if exist ""{f.New}"" rmdir /s /q ""{f.New}""
exit /b 0

rem ---- one file or folder: installed one aside, new one in. A virus scan can hold a file for a moment, so retry ----
:swap
set /a t=0
:swaptry
if exist ""{installDir}\%~1"" move /y ""{installDir}\%~1"" ""{f.Old}\"" > nul 2>&1
if not exist ""{installDir}\%~1"" move /y ""{f.New}\%~1"" ""{installDir}\"" > nul 2>&1
if not exist ""{f.New}\%~1"" exit /b 0
set /a t+=1
if %t% geq 15 exit /b 1
ping -n 2 127.0.0.1 > nul
goto swaptry

:restore
set /a t=0
:restoretry
if exist ""{installDir}\%~1\"" rmdir /s /q ""{installDir}\%~1""
move /y ""{f.Old}\%~1"" ""{installDir}\"" > nul 2>&1
if not exist ""{f.Old}\%~1"" exit /b 0
set /a t+=1
if %t% geq 15 exit /b 1
ping -n 2 127.0.0.1 > nul
goto restoretry
".ReplaceLineEndings("\r\n");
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
