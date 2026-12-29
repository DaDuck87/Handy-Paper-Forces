using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MettleShopManager.Services;

/// <summary>
/// Checks GitHub Releases for a newer build than the one running, and installs it. A running .exe can't
/// replace itself, so a short-lived helper script does that part. Everything slow (download, checks,
/// unpacking, copying next to the installed files, a first test start) happens while the program is still
/// open; once it closes, the helper only renames the files into place and opens the program again.
/// </summary>
public static class UpdateService
{
    private const string Owner = "DaDuck87";
    // By the repository's number, which stays the same if the repository is renamed.
    private const string LatestReleaseApiUrl = "https://api.github.com/repositories/1503303518/releases/latest";

    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string Notes { get; set; } = "";
        /// <summary>SHA-256 of the zip as published by GitHub for the release asset (lower-case hex).</summary>
        public string Sha256 { get; set; } = "";
        public long Size { get; set; }
        /// <summary>The release's tag in the repository, e.g. v0.42.1-beta.</summary>
        public string Tag { get; set; } = "";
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
    /// <summary>%LOCALAPPDATA%\MettleShopManager\updater: the update log and the start-up markers.</summary>
    public static string StateFolder
    {
        get
        {
            var f = Path.Combine(UpdaterHome(), "updater");
            Directory.CreateDirectory(f);
            return f;
        }
    }
    /// <summary>Set by the program at start-up (see NameChangeService).</summary>
    public static Func<string> UpdaterHome { get; set; } = () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MettleShopManager");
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

    /// <summary>Opened by the copy of the program that finished the update, so there is nothing left to finish.</summary>
    public static void MarkOpened() { try { File.WriteAllText(StartedOkFile, CurrentVersion); } catch { } }

    /// <summary>For the windows to come to the front, as after any update.</summary>
    public static void SetJustUpdated() => JustUpdated = true;

    /// <summary>Adds a line to the update log.</summary>
    public static void Note(string text) => Log(text);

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
            foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "MettleShopManager_Update_*"))
                if (Directory.GetLastWriteTime(d) < DateTime.Now.AddHours(-1))
                    try { Directory.Delete(d, true); } catch { }
            // Files moved aside by an update (see RemoveLinks and PutInPlace).
            var aside = Directory.GetDirectories(AppContext.BaseDirectory, OldFolderPrefix + "*").Append(Path.Combine(AppContext.BaseDirectory, "update-same"));
            Task.Run(() => { foreach (var d in aside) try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { } });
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
               && u.AbsolutePath.Split('/') is ["", var owner, not "", "releases", "download", _, _]
               && owner.Equals(Owner, StringComparison.OrdinalIgnoreCase)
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
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MettleShopManager-Updater");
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

        return new UpdateInfo { Version = cleanTag, DownloadUrl = assetUrl, Notes = notes, Sha256 = ParseDigest(digest), Size = size, Tag = tag };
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
        internal Func<bool>? Undo; // puts the previous files back, when the new ones are in place already
        /// <summary>Closes the program; the waiting helper swaps the files and opens it again.</summary>
        public void Restart()
        {
            Log("Closing the program");
            File.WriteAllText(GoFile, "go");
            AppLifetime.ShutdownForUpdate();
        }
        /// <summary>Leaves the installed version as it is.</summary>
        public void Cancel()
        {
            // If the previous files can't be put back now, the helper isn't told to stop: it does that once the program closes.
            if (Undo is { } undo && !undo()) { _restoreWhenClosed = true; return; }
            try { File.WriteAllText(CancelFile, "cancel"); } catch { }
        }
    }

    private static bool _restoreWhenClosed;

    /// <summary>Does everything that can be done while the program is open: downloads and checks the update,
    /// unpacks what changed next to the installed files, puts it in place and test-starts it. (Windows lets files in
    /// use be renamed, and the open program keeps using the ones it has loaded.) When most files changed, as with a new
    /// version of .NET, the update is test-started in its own folder and put in place after closing instead.
    /// Throws, with the previous version back in place, if any step fails. All of it runs away from
    /// the caller's thread: with a slow disk or a virus scan, even looking at a file can take seconds.</summary>
    public static Task<PreparedUpdate> PrepareAsync(UpdateInfo info, IProgress<UpdateProgress>? progress, CancellationToken cancel) =>
        Task.Run(async () =>
        {
            try { return await PrepareInBackground(info, progress, cancel, allowInPlace: true); }
            catch (NotInPlaceException) when (!cancel.IsCancellationRequested) { return await PrepareInBackground(info, progress, cancel, allowInPlace: false); }
        }, CancellationToken.None);

    /// <summary>The files couldn't be swapped while the program is open (it is done after closing then).</summary>
    private sealed class NotInPlaceException(Exception inner) : Exception("The files couldn't be replaced while the program is open: " + inner.Message, inner);

    private static async Task<PreparedUpdate> PrepareInBackground(UpdateInfo info, IProgress<UpdateProgress>? progress, CancellationToken cancel, bool allowInPlace)
    {
        void Report(double percent, string step) => progress?.Report(new UpdateProgress(percent, step));

        if (!IsTrustedDownloadUrl(info.DownloadUrl))
            throw new InvalidOperationException("The update's download address isn't one of this program's GitHub releases, so it wasn't used.");

        if (_restoreWhenClosed)
            throw new InvalidOperationException("Close the program and open it again first, so that the last update can be put back completely.");

        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName!;
        var exeName = Path.GetFileName(exePath);

        var stagingDir = Path.Combine(Path.GetTempPath(), "MettleShopManager_Update_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDir);
        var files = new HelperFiles(installDir, stagingDir);
        var prepared = new PreparedUpdate { GoFile = files.Go, CancelFile = files.Cancel };
        var helperStarted = false;
        var unpackedInPlace = false;
        Log($"Update from v{CurrentVersion} to v{info.Version}: downloading", start: allowInPlace);
        try
        {
            // Installed somewhere that needs admin rights (e.g. Program Files)? Then all of it is unpacked in the temp
            // folder, and the helper runs elevated (Windows asks once) and copies it from there.
            var needsAdmin = !CanWrite(installDir);
            var sourceDir = needsAdmin ? Path.Combine(stagingDir, "extracted") : files.New;
            unpackedInPlace = !needsAdmin;

            // 1. Download only the files that changed, straight into the program's folder (0-75%).
            (List<string> Linked, bool ChangesOnly)? unpacked = null;
            if (!needsAdmin)
                try
                {
                    Report(0, "Downloading...");
                    var expected = await DownloadFileList(info, cancel);
                    ClearFolder(sourceDir, files.Same); // left by an update that was cancelled
                    using var remote = new RemoteFile(info.DownloadUrl, info.Size, cancel);
                    using var zip = new ZipArchive(remote, ZipArchiveMode.Read);
                    unpacked = Unpack(zip, sourceDir, installDir, (done, total) =>
                        Report(75.0 * (total > 0 ? (double)done / total : 1), $"Downloading... {done / 1048576.0:0} of {total / 1048576.0:0} MB"), cancel, expected, allowInPlace);
                    Log($"Downloaded and unpacked what changed ({remote.Received / 1048576.0:0.0} of {info.Size / 1048576.0:0} MB)");
                }
                catch (Exception ex) when (!cancel.IsCancellationRequested)
                {
                    Log("Couldn't download only what changed, so all of it is downloaded: " + ex.Message);
                }
            var (linked, changesOnly) = unpacked ?? await DownloadAll();

            var newExe = Path.Combine(sourceDir, exeName);
            if (!File.Exists(newExe))
                throw new InvalidOperationException("The downloaded update doesn't contain " + exeName + ".");
            // Is the program inside really the version being installed?
            if (VerifyProgram(newExe, info.Version) is string wrong)
                throw new InvalidOperationException(wrong);

            var relaunch = needsAdmin ? $@"explorer.exe ""{exePath}""" : $@"start """" /d ""{installDir}"" ""{exePath}""";
            var batPath = Path.Combine(stagingDir, "apply_update.bat");
            File.WriteAllText(batPath, BuildScript(Environment.ProcessId, installDir, needsAdmin ? sourceDir : null, exeName, relaunch, info.Version, files, inPlace: changesOnly),
                new System.Text.UTF8Encoding(false));

            if (needsAdmin)
            {
                // 4. The elevated helper copies the files in (65-75%).
                Report(65, "Copying the new files. Windows may ask for permission...");
                helperStarted = true;
                await Creep(StartHelper(batPath, files, installDir, elevated: true, cancel), 65, 75, "Copying the new files. Windows may ask for permission...");
            }

            // 5. Start the new version once without opening it (75-99%). This proves it runs on this PC, and gets
            // the virus scan of a program Windows hasn't seen before out of the way while this one is still open.
            if (changesOnly)
            {
                // Everything else in the folder stays as it is: with a virus scanner, even linking a file can take half a second.
                await PutInPlace();
                return prepared;
            }
            Log($"Unpacked ({linked.Count} files unchanged). Test-starting the new version");
            // The helper gets ready meanwhile; it does nothing until the program closes.
            var helperReady = Task.CompletedTask;
            if (!needsAdmin)
            {
                helperStarted = true;
                helperReady = StartHelper(batPath, files, installDir, elevated: false, cancel);
            }
            await Creep(TestStart(Path.Combine(files.New, exeName), cancel), 75, 99, "Checking that the new version starts. Windows may scan it first...");
            Log("The new version starts. Getting ready to restart");
            if (!needsAdmin)
            {
                RemoveLinks(linked, files.New, files.Same);
                await helperReady;
            }
            cancel.ThrowIfCancellationRequested();
            Log("Ready to restart");
            return prepared;

            // Only a few files changed: swap them now, by renaming, and test-start the program where it is.
            async Task PutInPlace()
            {
                Log("Unpacked only what changed. Putting it in place");
                Report(76, "Putting the new files in place...");
                if (Directory.Exists(files.Old)) Directory.Move(files.Old, Path.Combine(installDir, OldFolderPrefix + Guid.NewGuid().ToString("N")));
                Directory.CreateDirectory(files.Old);
                // From here on the helper puts the previous files back if this program closes before it is done.
                helperStarted = true;
                await StartHelper(batPath, files, installDir, elevated: false, cancel);
                var names = Directory.GetFiles(files.New).Select(f => Path.GetFileName(f)).ToList();
                prepared.Undo = () => SwapBack(names, installDir, files.New, files.Old);
                try { SwapIn(names, installDir, files.New, files.Old); }
                catch (Exception ex) { throw new NotInPlaceException(ex); }
                Log($"{names.Count} files in place. Test-starting the new version");
                await Creep(TestStart(exePath, cancel), 78, 99, "Checking that the new version starts. Windows may scan it first...");
                cancel.ThrowIfCancellationRequested();
                Log("The new version starts. Ready to restart");
            }

            // The whole release: when the list of its files, or a part of the zip, can't be had.
            async Task<(List<string>, bool)> DownloadAll()
            {
                // Download (0-50%)
                var zipPath = Path.Combine(stagingDir, "update.zip");
                Report(0, "Downloading...");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("MettleShopManager-Updater");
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
                            Report(50.0 * Math.Min(1, (double)done / total), $"Downloading... {done / 1048576.0:0} of {total / 1048576.0:0} MB");
                    }
                }

                // Genuine? (fingerprint and size published by GitHub for this exact release file)
                Log("Downloaded. Checking it");
                Report(50, "Checking the download is genuine...");
                if (VerifyDownload(zipPath, info) is string bad)
                    throw new InvalidOperationException(bad);

                // Unpack (53-75%), straight into the program's folder where possible, so that nothing is written (and
                // virus-scanned) twice.
                Log(needsAdmin ? "Checked. Unpacking in the temp folder" : "Checked. Unpacking in the program's folder");
                Report(53, "Unpacking...");
                ClearFolder(sourceDir, files.Same); // left by an update that was cancelled
                // (Unpacked in place, files that didn't change are linked to the installed ones instead of written again.)
                return Unpack(zipPath, sourceDir, needsAdmin ? null : installDir, (done, total) =>
                    Report(53 + (needsAdmin ? 12 : 22) * (total > 0 ? (double)done / total : 1), $"Unpacking... {done / 1048576.0:0} of {total / 1048576.0:0} MB"), cancel, allowInPlace);
            }

            // For steps that can't say how far they are: the bar keeps moving, slower and slower, until they finish.
            async Task Creep(Task work, double from, double to, string step)
            {
                var clock = Stopwatch.StartNew();
                while (await Task.WhenAny(work, Task.Delay(250, CancellationToken.None)) != work)
                    Report(from + (to - from) * clock.Elapsed.TotalSeconds / (clock.Elapsed.TotalSeconds + 25), step);
                await work;
            }
        }
        catch (Exception ex)
        {
            Log("Stopped, nothing was installed: " + (ex is OperationCanceledException ? "cancelled" : ex.Message));
            // The helper tidies up what it copied; otherwise the downloaded files go here (or at a later start).
            if (helperStarted) prepared.Cancel();
            else try { Directory.Delete(stagingDir, true); } catch { }
            if (unpackedInPlace) try { ClearFolder(files.New, files.Same); } catch { }
            throw;
        }
    }

    private static void Log(string text, bool start = false)
    {
        try
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}";
            if (start) File.WriteAllText(UpdateLogFile, line); else File.AppendAllText(UpdateLogFile, line);
        }
        catch { }
    }

    /// <summary>Unpacks a release, reporting the bytes written so far and in total. If the zip holds everything
    /// inside one top-level folder (e.g. "publish-win\"), that folder is left out. Files that are the same in
    /// <paramref name="installedDir"/> aren't written: when they are most of the release they are left out
    /// (ChangesOnly), otherwise they are linked from there. Linked: the linked files that needn't be installed
    /// (all but those in a subfolder with changes, which is swapped as a whole).</summary>
    public static (List<string> Linked, bool ChangesOnly) Unpack(string zipPath, string folder, string? installedDir, Action<long, long>? report, CancellationToken cancel, bool allowChangesOnly = true)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        return Unpack(zip, folder, installedDir, report, cancel, null, allowChangesOnly);
    }

    /// <param name="expected">The SHA-256 each file must have (see ParseFileList), or null when the zip was checked as a whole.</param>
    public static (List<string> Linked, bool ChangesOnly) Unpack(ZipArchive zip, string folder, string? installedDir, Action<long, long>? report, CancellationToken cancel,
        Dictionary<string, string>? expected, bool allowChangesOnly = true)
    {
        var entries = zip.Entries.Select(x => (Entry: x, Name: x.FullName.Replace('\\', '/'))).Where(x => !x.Name.EndsWith('/')).ToList();
        while (entries.Count > 0 && entries[0].Name.IndexOf('/') is var cut and > 0 &&
               entries.All(x => x.Name.StartsWith(entries[0].Name[..(cut + 1)], StringComparison.Ordinal)))
            entries = entries.Select(x => (x.Entry, x.Name[(cut + 1)..])).ToList();

        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        // One look at the folder instead of one at each file.
        var installedFiles = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        if (installedDir != null)
            foreach (var f in new DirectoryInfo(installedDir).EnumerateFiles()) installedFiles[f.Name] = f;
        FileInfo? Installed(string name) => name.Contains('/') ? new FileInfo(Path.Combine(installedDir!, name)) : installedFiles.GetValueOrDefault(name);
        var same = new HashSet<string>();
        if (installedDir != null)
            foreach (var (entry, name) in entries)
            {
                cancel.ThrowIfCancellationRequested();
                if (Installed(name) is { } f && IsSameFile(f, entry)) same.Add(name);
            }
        var changesOnly = allowChangesOnly && same.Count > entries.Count / 2 && !entries.Any(x => x.Name.Contains('/'));

        var linked = new List<(string Name, string Target)>();
        var write = new List<(ZipArchiveEntry Entry, string Name, string Target)>();
        foreach (var (entry, name) in entries)
        {
            cancel.ThrowIfCancellationRequested();
            var target = Path.GetFullPath(Path.Combine(root, name));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The download contains a file that would land outside the program's folder.");
            if (changesOnly && same.Contains(name)) continue;
            if (name.Contains('/')) Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (same.Contains(name) && TryLink(target, Path.Combine(installedDir!, name)))
                linked.Add((name, target));
            else write.Add((entry, name, target));
        }

        long total = write.Sum(x => x.Entry.Length), done = 0;
        var buffer = new byte[1024 * 1024];
        foreach (var (entry, name, target) in write)
        {
            using var sha = expected == null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var src = entry.Open())
            using (var dst = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1)) // buffered here already
                for (int n; (n = src.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)) > 0;)
                {
                    cancel.ThrowIfCancellationRequested();
                    dst.Write(buffer, 0, n);
                    sha?.AppendData(buffer, 0, n);
                    done += n;
                    report?.Invoke(done, total);
                }
            if (sha != null && (!expected!.TryGetValue(name, out var want) || Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant() != want))
                throw new InvalidDataException($"{name} doesn't match the release's list of files.");
            File.SetLastWriteTime(target, entry.LastWriteTime.LocalDateTime);
        }
        static string Top(string name) => name.Contains('/') ? name[..name.IndexOf('/')] : "";
        var changedFolders = write.Select(x => Top(x.Name)).Where(x => x != "").ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (linked.Where(x => !changedFolders.Contains(Top(x.Name))).Select(x => x.Target).ToList(), changesOnly);
    }

    /// <summary>The release's list of files with their SHA-256, from the repository at the release's tag. With it, single
    /// files of the zip can be checked without downloading all of it.</summary>
    private static async Task<Dictionary<string, string>> DownloadFileList(UpdateInfo info, CancellationToken cancel)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MettleShopManager-Updater");
        return ParseFileList(await http.GetStringAsync($"https://raw.githubusercontent.com/{Owner}/{new Uri(info.DownloadUrl).AbsolutePath.Split('/')[2]}/" + Uri.EscapeDataString(info.Tag) + "/release-files.txt", cancel), info.Sha256);
    }

    /// <summary>Reads release-files.txt (made by installer/make_release.py): a line "SHA-256, two spaces, name" for the
    /// zip and for each file in it. The first line must be the zip GitHub published (its own SHA-256 of it).</summary>
    public static Dictionary<string, string> ParseFileList(string text, string zipSha256)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split("  ", 2)).ToList();
        if (zipSha256.Length != 64 || lines.Count < 2 || lines.Any(l => l.Length != 2 || l[0].Length != 64) || lines[0][0] != zipSha256)
            throw new InvalidDataException("The list of files isn't for this release.");
        return lines.Skip(1).ToDictionary(l => l[1], l => l[0], StringComparer.Ordinal);
    }

    /// <summary>A file on a web server, of which only the parts that are read are downloaded.</summary>
    private sealed class RemoteFile : Stream
    {
        private const int Block = 2 * 1024 * 1024;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };
        private readonly Dictionary<long, byte[]> _blocks = new();
        private readonly CancellationToken _cancel;
        private readonly long _length;
        private Uri _url;

        public RemoteFile(string url, long length, CancellationToken cancel)
        {
            (_url, _length, _cancel) = (new Uri(url), length, cancel);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MettleShopManager-Updater");
        }

        /// <summary>Bytes downloaded so far.</summary>
        public long Received { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position >= _length || count == 0) return 0;
            var number = Position / Block;
            if (!_blocks.TryGetValue(number, out var block)) _blocks[number] = block = Fetch(number * Block);
            var at = (int)(Position % Block);
            var n = Math.Min(count, block.Length - at);
            Array.Copy(block, at, buffer, offset, n);
            Position += n;
            return n;
        }

        private byte[] Fetch(long from)
        {
            var to = Math.Min(from + Block, _length) - 1;
            using var request = new HttpRequestMessage(HttpMethod.Get, _url);
            request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(from, to);
            using var resp = _http.Send(request, HttpCompletionOption.ResponseHeadersRead, _cancel);
            var range = resp.Content.Headers.ContentRange;
            if (resp.StatusCode != System.Net.HttpStatusCode.PartialContent || range?.From != from || range.To != to || range.Length != _length)
                throw new IOException($"The server didn't send the part that was asked for ({(int)resp.StatusCode}).");
            _url = resp.RequestMessage?.RequestUri ?? _url; // where GitHub sent us: saves asking again for every part
            var data = new byte[to - from + 1];
            using var body = resp.Content.ReadAsStream(_cancel);
            body.ReadExactly(data);
            Received += data.Length;
            return data;
        }

        public override long Position { get; set; }
        public override long Length => _length;
        public override long Seek(long offset, SeekOrigin origin) =>
            Position = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => Position + offset, _ => _length + offset };
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) _http.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Same size and the same checksum. For .NET and library files the same time stamp will do (they keep the
    /// one they were published with), which saves reading 170 MB; zip times are in steps of 2 seconds. This program's
    /// own files are always read: two versions of one can easily have the same size.</summary>
    public static bool IsSameFile(FileInfo f, ZipArchiveEntry entry)
    {
        try
        {
            if (!f.Exists || f.Length != entry.Length) return false;
            var own = f.Name.StartsWith("MettleShopManager", StringComparison.OrdinalIgnoreCase);
            if (!own && Math.Abs((f.LastWriteTime - entry.LastWriteTime.LocalDateTime).TotalSeconds) <= 2) return true;
            using var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Crc32(s) == entry.Crc32;
        }
        catch { return false; }
    }

    /// <summary>The checksum zip files use.</summary>
    public static uint Crc32(Stream s)
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        var crc = 0xFFFFFFFF;
        var buffer = new byte[256 * 1024];
        for (int n; (n = s.Read(buffer)) > 0;)
            foreach (var b in buffer.AsSpan(0, n)) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    /// <summary>A second name for the same file on the same drive; false where the drive can't do that.</summary>
    private static bool TryLink(string link, string existing) => OperatingSystem.IsWindows() && CreateHardLink(link, existing, IntPtr.Zero);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string link, string existing, IntPtr security);

    /// <summary>Takes the unchanged files out again once the new version has been test-started, so that only
    /// changed files are swapped. Files this program has loaded can't be deleted under any name while it runs, only
    /// renamed: those go to a folder the helper removes once it has closed. Any that stay are swapped, which does no harm.</summary>
    private static void RemoveLinks(List<string> links, string newDir, string sameDir)
    {
        foreach (var l in links) DeleteOrMoveAside(l, sameDir);
        foreach (var d in Directory.GetDirectories(newDir))
            if (!Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Any()) try { Directory.Delete(d, true); } catch { }
    }

    private const string OldFolderPrefix = "update-old-";

    /// <summary>Moves the named files from newDir into installDir, and the ones they replace to oldDir.</summary>
    public static void SwapIn(List<string> names, string installDir, string newDir, string oldDir)
    {
        foreach (var n in names)
        {
            var installed = Path.Combine(installDir, n);
            if (File.Exists(installed)) MoveWithRetry(installed, Path.Combine(oldDir, n));
            MoveWithRetry(Path.Combine(newDir, n), installed);
        }
    }

    /// <summary>Undoes SwapIn, also when it was only half done. False if a file couldn't be moved.</summary>
    public static bool SwapBack(List<string> names, string installDir, string newDir, string oldDir)
    {
        var all = true;
        foreach (var n in names)
            try
            {
                string installed = Path.Combine(installDir, n), old = Path.Combine(oldDir, n), fresh = Path.Combine(newDir, n);
                if (File.Exists(fresh) && !File.Exists(old)) continue; // not swapped
                if (File.Exists(installed)) MoveWithRetry(installed, fresh);
                if (File.Exists(old)) MoveWithRetry(old, installed);
            }
            catch (Exception ex) { all = false; Log($"{n} couldn't be put back yet: {ex.Message}"); }
        return all;
    }

    /// <summary>A virus scan can hold a file for a moment.</summary>
    private static void MoveWithRetry(string from, string to)
    {
        for (var tries = 1; ; tries++)
            try { File.Move(from, to); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && tries < 20) { Thread.Sleep(250); }
    }

    private static void DeleteOrMoveAside(string file, string asideDir)
    {
        try { File.Delete(file); }
        catch
        {
            try
            {
                Directory.CreateDirectory(asideDir);
                File.Move(file, Path.Combine(asideDir, Guid.NewGuid().ToString("N")));
            }
            catch { }
        }
    }

    /// <summary>Removes a folder of new files, also when it still holds links to files this program has loaded
    /// (an update cancelled during the test start): see RemoveLinks.</summary>
    public static void ClearFolder(string folder, string asideDir)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) DeleteOrMoveAside(f, asideDir);
        Directory.Delete(folder, true);
    }

    /// <summary>Starts the helper script and waits until it is ready for the program to close.</summary>
    private static async Task StartHelper(string batPath, HelperFiles files, string installDir, bool elevated, CancellationToken cancel)
    {
        Process? helper;
        try
        {
            helper = Process.Start(new ProcessStartInfo
            {
                FileName = batPath,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                Verb = elevated ? "runas" : "",
            });
        }
        catch (System.ComponentModel.Win32Exception) when (elevated)
        {
            throw new InvalidOperationException("The update needs administrator permission to install into " + installDir +
                ", and it wasn't given. Try again and choose Yes, or move the program to a folder you own (e.g. Documents).");
        }
        await WaitForHelper(files, helper, cancel);
    }

    /// <summary>Waits until the helper is ready (elevated, it copies the new files first).</summary>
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
            New = Path.Combine(installDir, "update-new"); Old = Path.Combine(installDir, "previous-version"); Same = Path.Combine(installDir, "update-same");
            Ready = Path.Combine(stagingDir, "ready.txt"); Failed = Path.Combine(stagingDir, "failed.txt");
            Go = Path.Combine(stagingDir, "go.txt"); Cancel = Path.Combine(stagingDir, "cancel.txt");
            StartedOk = startedOk; Undone = undone; Log = log;
        }
        public string New, Old, Same, Ready, Failed, Go, Cancel, StartedOk, Undone, Log;
    }

    /// <summary>The helper script (see PrepareAsync). It must have Windows (CRLF) line endings: cmd.exe can fail
    /// to find goto labels without them. chcp 65001: it is written as UTF-8, so folder names with accents work.
    /// It waits for *this* process by id, so another open copy can't stall it. ping is the delay because
    /// timeout.exe fails when the window has no console input. An undo stops only the copy running from this
    /// install folder (by its full path).</summary>
    /// <param name="copyFrom">Where to copy the new files from first, or null when they are in place already.</param>
    /// <param name="inPlace">The program swaps the files itself before it closes; put them back if it closes without a go.</param>
    public static string BuildScript(int pid, string installDir, string? copyFrom, string exeName, string relaunch, string version, HelperFiles f, bool inPlace = false)
    {
        var exePath = installDir + "\\" + exeName;
        var psExe = exePath.Replace("'", "''");
        var copy = copyFrom == null ? "" : $@">> ""{f.Log}"" echo %date% %time% Copying the new files in
if exist ""{f.New}"" rmdir /s /q ""{f.New}""
xcopy ""{copyFrom}\*"" ""{f.New}\"" /E /Y /I /Q > nul
if errorlevel 1 goto nocopy
";
        var swap = inPlace ? "" : $@"rem ---- swap the files: renames only, the previous version stays in its own folder ----
>> ""{f.Log}"" echo %date% %time% Closed. Swapping the files
if exist ""{f.Old}"" rmdir /s /q ""{f.Old}""
mkdir ""{f.Old}""
if exist ""{f.Same}"" rmdir /s /q ""{f.Same}""
rem ---- all the files in one go first: cmd reads this script again from disk (and a virus scanner checks it
rem ---- again) for every line of a called label, which took half a second per file. What didn't move is retried ----
for %%F in (""{f.New}\*"") do if exist ""{installDir}\%%~nxF"" move /y ""{installDir}\%%~nxF"" ""{f.Old}\"" > nul 2>&1
for %%F in (""{f.New}\*"") do if not exist ""{installDir}\%%~nxF"" move /y ""{f.New}\%%~nxF"" ""{installDir}\"" > nul 2>&1
for %%F in (""{f.New}\*"") do call :swap ""%%~nxF"" || goto rollback
for /d %%F in (""{f.New}\*"") do call :swap ""%%~nxF"" || goto rollback
";
        // The new files are renamed out of the way first: unlike replacing them, that works while they are in use.
        var restore = $@"if not exist ""{f.New}"" mkdir ""{f.New}""
for %%F in (""{f.Old}\*"") do if exist ""{installDir}\%%~nxF"" move /y ""{installDir}\%%~nxF"" ""{f.New}\"" > nul 2>&1
for %%F in (""{f.Old}\*"") do move /y ""{f.Old}\%%~nxF"" ""{installDir}\"" > nul 2>&1
for %%F in (""{f.Old}\*"") do call :restore ""%%~nxF""
for /d %%F in (""{f.Old}\*"") do call :restore ""%%~nxF""
";
        return $@"@echo off
chcp 65001 > nul
{copy}> ""{f.Ready}"" echo ready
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
if exist ""{f.StartedOk}"" del ""{f.StartedOk}""
{swap}>> ""{f.Log}"" echo %date% %time% {(inPlace ? "Closed" : "Swapped")}. Opening the new version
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
{restore}> ""{f.Undone}"" echo {version}
{relaunch}
>> ""{f.Log}"" echo %date% %time% Previous version opened
goto tidy
:nocopy
>> ""{f.Log}"" echo %date% %time% The new files couldn't be copied. Nothing was installed
> ""{f.Failed}"" echo failed
goto tidy
:cancelled
>> ""{f.Log}"" echo %date% %time% Stopped before the restart. Nothing was installed
{(copyFrom == null ? $@"rem ---- the program removed the new files itself, and may be unpacking them again for a next try ----
if exist ""{f.Cancel}"" exit /b 0
" : "")}{(inPlace ? restore : "")}goto tidy
:stuck
>> ""{f.Log}"" echo %date% %time% The program couldn't be closed. Nothing was installed
{(inPlace ? restore : "")}goto tidy
:done
>> ""{f.Log}"" echo %date% %time% The new version opened
:tidy
if exist ""{f.Same}"" rmdir /s /q ""{f.Same}""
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
if exist ""{installDir}\%~1"" move /y ""{installDir}\%~1"" ""{f.New}\"" > nul 2>&1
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
            var probe = Path.Combine(folder, ".msm-write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}
