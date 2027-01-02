using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace NotchHUD;

/// <summary>
/// Checks GitHub for a newer release and installs it: downloads the zip,
/// unpacks it next to the data folder, then a small script waits for
/// NotchHUD to exit, copies the new files over the program folder and
/// starts it again. Settings and history live in %LOCALAPPDATA% and are
/// never touched.
/// </summary>
sealed class Updater
{
    const string Repo = "cagatay-softgineer/NotchHUD";
    static readonly HttpClient Http = MakeClient();

    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));
    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

    // Set from a worker thread, read on the UI thread.
    public volatile string? LatestTag;     // e.g. "v1.0.2" when newer than Current
    public volatile string? AssetUrl;
    volatile string? _assetSha;            // SHA-256 GitHub publishes for that file
    public volatile string? ReleaseUrl;
    public volatile string? Notes;
    public volatile string State = "";     // "", "checking", "downloading", "error: …"

    void Failed(string what, Exception ex)
    {
        var r = Explain.Download(ex);
        State = "error: " + r.Short;
        Log.Write($"{what} failed: {ex.Message}");
        Problems.Going("own-update", $"{(what == "update check" ? "Could not look for updates" : "The update could not be installed")}: {r.Short}", 1, r.Why, r.Fix);
    }
    volatile bool _announce;               // a newer version was found and not yet shown
    volatile bool _reportLatest;           // a manual check found nothing new
    long _lastCheck = long.MinValue / 2;

    public bool Available => LatestTag != null && AssetUrl != null;

    /// <summary>How this copy was installed, which decides what to download and how to replace it.</summary>
    public enum Kind { Zip, Portable, Installed }

#pragma warning disable IL3000 // an empty Location is exactly how a single-file (portable) build is recognised
    public static Kind InstallKind { get; } =
        string.IsNullOrEmpty(typeof(Updater).Assembly.Location) ? Kind.Portable // single-file exe
#pragma warning restore IL3000
        : File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe")) ? Kind.Installed
        : Kind.Zip;

    static string AssetSuffix => InstallKind switch
    {
        Kind.Portable => "-portable.exe",
        Kind.Installed => "-setup.exe",
        _ => "-win-x64.zip",
    };
    public bool Busy => State is "checking" or "downloading";

    static HttpClient MakeClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NotchHUD-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    static Version? ParseTag(string tag) =>
        Version.TryParse(tag.TrimStart('v', 'V').Split('-', '+')[0], out var v) ? Normalize(v) : null;

    /// <summary>Checks at most every <paramref name="everyMs"/> unless forced.</summary>
    public void CheckSoon(bool manual, long everyMs = 6 * 3600_000)
    {
        long now = Environment.TickCount64;
        if (Busy || (!manual && now - _lastCheck < everyMs)) return;
        _lastCheck = now;
        State = "checking";
        Task.Run(async () =>
        {
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
                var root = doc.RootElement;
                string tag = root.GetProperty("tag_name").GetString() ?? "";
                var v = ParseTag(tag);
                string? asset = null, sha = null;
                foreach (var a in root.GetProperty("assets").EnumerateArray())
                {
                    string name = a.GetProperty("name").GetString() ?? "";
                    if (name.EndsWith(AssetSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        asset = a.GetProperty("browser_download_url").GetString();
                        if (a.TryGetProperty("digest", out var d) && d.GetString() is { } digest && digest.StartsWith("sha256:")) sha = digest[7..];
                        break;
                    }
                }
                Problems.Over("own-update");
                if (v != null && v > Current && asset == null)
                {
                    // Newer, but without the kind of file this copy needs: saying "up to date" would be wrong.
                    LatestTag = null;
                    Problems.Going("own-update", $"{tag} is out, but without a download for this kind of installation", 1,
                        "The release has no file that fits the way NotchHUD was installed here. It may still be uploading.",
                        new[] { "Try again in an hour.", "Or download the installer from GitHub and run it; settings and history are kept." });
                    State = "error: " + tag + " has no download for this installation yet";
                    if (manual) _reportLatest = true;
                    return;
                }
                if (v != null && v > Current && asset != null)
                {
                    bool fresh = LatestTag != tag;
                    AssetUrl = asset;
                    _assetSha = sha;
                    ReleaseUrl = root.TryGetProperty("html_url", out var u) ? u.GetString() : null;
                    Notes = root.TryGetProperty("body", out var b) ? b.GetString() : null;
                    LatestTag = tag;
                    if (fresh || manual) _announce = true;
                    Log.Write($"update: {tag} available (running {CurrentText})");
                }
                else
                {
                    LatestTag = null;
                    if (manual) _reportLatest = true;
                }
                State = "";
            }
            catch (Exception ex)
            {
                Failed("update check", ex);
                if (manual) _reportLatest = true;
            }
        });
    }

    long _lastList = long.MinValue / 2;
    volatile bool _newList;

    /// <summary>Fetches the lists of hardware and games once a day, so what comes out after this version is recognised.</summary>
    public void RefreshHardwareList()
    {
        long now = Environment.TickCount64;
        if (now - _lastList < 24 * 3600_000L) return;
        _lastList = now;
        Task.Run(async () =>
        {
            try
            {
                string json = await Http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/main/hardware.json");
                if (HardwareList.Accept(json))
                {
                    Log.Write("hardware list updated to " + HardwareList.Current.Updated);
                    _newList = true;
                }
                // The same for games: new ones, their settings and what they need.
                if (GameList.Accept(await Http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/main/games.json"))) Log.Write("game list updated to " + GameList.Current.Updated);
                // And for computers: makers, their driver pages and the newest graphics drivers.
                if (ComputerList.Accept(await Http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/main/computers.json"))) Log.Write("computer list updated to " + ComputerList.Current.Updated);
            }
            catch (Exception ex) { Log.Write("list check failed: " + ex.Message); }
        });
    }

    /// <summary>True once after a newer hardware list arrived.</summary>
    public bool TakeHardwareList() { if (!_newList) return false; _newList = false; return true; }

    /// <summary>True once per newly found version (or per manual check that found one).</summary>
    public bool TakeAnnouncement() { if (!_announce) return false; _announce = false; return true; }

    /// <summary>True once after a manual check that found no newer version (or failed).</summary>
    public bool TakeUpToDate() { if (!_reportLatest) return false; _reportLatest = false; return true; }

    /// <summary>
    /// How the last update went, from what the installer script left behind: null when there was none,
    /// else the version, or what went wrong.
    /// </summary>
    internal static (bool Ok, string Text, string Why, string[]? Fix)? LastResult(string work, Version running)
    {
        string result = Path.Combine(work, "install.log"), expected = Path.Combine(work, "expected.txt");
        string tag = File.Exists(expected) ? File.ReadAllText(expected).Trim() : "";
        const string ByHand = "Download the installer from GitHub and run it; settings and history are kept.";
        if (File.Exists(result))
        {
            string text = File.ReadAllText(result).Trim();
            if (text.StartsWith("installed"))
            {
                if (tag.Length > 0 && ParseTag(tag) is { } v && v > running)
                    return (false, $"{tag} was installed, but {running} is still running", "The new files went to another place than the copy that starts, or Windows kept the old ones because they were in use.",
                        new[] { "Restart the PC and look at the version in Settings.", "If it is still the old one, check which NotchHUD.exe the shortcut or the start-up task opens.", ByHand });
                return (true, text[9..].Trim(), "", null);
            }
            string first = text.Split('\n')[0].Trim();
            bool denied = first.Contains("denied", StringComparison.OrdinalIgnoreCase), used = first.Contains("being used", StringComparison.OrdinalIgnoreCase), setup = first.Contains("setup exited");
            string why = denied ? "Windows did not allow the program files to be replaced. A virus scanner, or a folder that is write-protected, does that."
                : used ? "One of the program files was still open, so it could not be replaced."
                : setup ? "The installer ended with an error. A virus scanner that blocked it is the usual reason." : $"The installer script stopped: {first}";
            return (false, first.Length > 0 ? first : "the installer left no message", why,
                new[] { used ? "Restart the PC and update again before you start anything else." : "Allow NotchHUD in your virus scanner, then update again.", ByHand });
        }
        if (tag.Length > 0)
            return (false, $"{tag} was downloaded but never installed", "NotchHUD closed for the update, but the script that puts the new files in place did not finish. A rule that blocks PowerShell scripts, a virus scanner or a restart at that moment does that.",
                new[] { ByHand, "Or update again from the tray menu." });
        return null;
    }

    internal static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

    /// <summary>
    /// Where a new version is unpacked and started from. NotchHUD runs as administrator: in a folder of the user, any program
    /// could exchange the file between the check and the start, and would run as administrator too.
    /// </summary>
    internal static string WorkFolder => IsAdmin()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NotchHUD", "update")
        : Path.Combine(Log.Folder, "update");

    /// <summary>Up to version 3.4.2 it was here; the first start after an update from one of those finds its message there.</summary>
    internal static string OldWorkFolder => Path.Combine(Log.Folder, "update");

    static bool IsAdmin()
    {
        using var me = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(me).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    static readonly System.Security.Principal.SecurityIdentifier
        Admins = new(System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid, null), Machine = new(System.Security.Principal.WellKnownSidType.LocalSystemSid, null);

    /// <summary>An empty folder that only administrators can write to, when this program is one.</summary>
    internal static string Prepare(string work)
    {
        if (IsAdmin())
        {
            var root = new DirectoryInfo(Path.GetDirectoryName(work)!);
            // Somebody else may have made a folder of this name, to have a say in what happens in it.
            if (root.Exists && !OnlyAdmins(root)) root.Delete(true);
            var rights = new System.Security.AccessControl.DirectorySecurity();
            rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            rights.SetOwner(Admins);
            foreach (var who in new[] { Admins, Machine })
                rights.AddAccessRule(new(who, System.Security.AccessControl.FileSystemRights.FullControl,
                    System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit, System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow));
            FileSystemAclExtensions.Create(root, rights); // does nothing when it is there, so look again
            root.Refresh();
            if (!OnlyAdmins(root)) throw new InvalidDataException("the folder for the update could not be protected");
        }
        // Started by the last update, this program may still be in the folder, and Windows does not delete a folder in use.
        string full = Path.GetFullPath(work).TrimEnd('\\') + "\\";
        if ((Path.GetFullPath(Environment.CurrentDirectory).TrimEnd('\\') + "\\").StartsWith(full, StringComparison.OrdinalIgnoreCase))
            Environment.CurrentDirectory = AppContext.BaseDirectory;
        if (Directory.Exists(work)) Directory.Delete(work, true);
        Directory.CreateDirectory(work);
        return work;
    }

    /// <summary>A real folder that belongs to the administrators and that nobody else may change.</summary>
    internal static bool OnlyAdmins(DirectoryInfo folder)
    {
        if (!folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        var rights = folder.GetAccessControl();
        if (rights.GetOwner(typeof(System.Security.Principal.SecurityIdentifier)) is not System.Security.Principal.SecurityIdentifier owner || owner != Admins && owner != Machine) return false;
        return rights.AreAccessRulesProtected && rights.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Cast<System.Security.AccessControl.FileSystemAccessRule>()
            .All(r => r.AccessControlType == System.Security.AccessControl.AccessControlType.Deny || r.IdentityReference.Equals(Admins) || r.IdentityReference.Equals(Machine));
    }

    /// <summary>What puts the new version in place once this one has ended, leaves a message and starts it.</summary>
    internal static string Script(Kind kind, string download, string? files, string target, string exe, string work, int pid, string tag)
    {
        // PowerShell takes the curly ones for quotation marks as well, and a folder may be called Bob’s Games.
        static string Q(string s) => "'" + System.Text.RegularExpressions.Regex.Replace(s, "['\u2018-\u201B]", "$0$0") + "'";
        string replace = kind switch
        {
            Kind.Zip => $"  Copy-Item -Path (Join-Path {Q(files!)} '*') -Destination {Q(target)} -Recurse -Force",
            Kind.Portable => $"  Copy-Item -LiteralPath {Q(download)} -Destination {Q(exe)} -Force",
            _ => $"  $p = Start-Process -FilePath {Q(download)} -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -Wait -PassThru\r\n" +
                 "  if ($p.ExitCode -ne 0) { throw \"setup exited with code $($p.ExitCode)\" }",
        };
        return string.Join("\r\n", new[]
        {
            "$ErrorActionPreference = 'Stop'",
            $"$log = {Q(Path.Combine(work, "install.log"))}",
            $"try {{ Wait-Process -Id {pid} -Timeout 30 -ErrorAction SilentlyContinue }} catch {{ }}",
            "Start-Sleep -Milliseconds 500",
            "try {",
            replace,
            $"  {Q("installed " + tag)} | Out-File $log",
            "} catch { $_ | Out-File $log }",
            // In its own folder: started from here it would stay in the update folder, and the next update could not empty it.
            $"Start-Process -FilePath {Q(exe)} -WorkingDirectory {Q(Path.GetDirectoryName(exe) ?? target)}",
        });
    }

    /// <summary>
    /// Downloads and unpacks the new version, then calls <paramref name="exit"/>
    /// on the UI thread so the installer script can replace the files.
    /// </summary>
    public void Install(Control ui, Action exit)
    {
        if (!Available || Busy) return;
        string url = AssetUrl!, tag = LatestTag!;
        State = "downloading";
        Task.Run(async () =>
        {
            try
            {
                string work = Prepare(WorkFolder);
                string download = Path.Combine(work, "download" + (InstallKind == Kind.Zip ? ".zip" : ".exe"));
                await using (var src = await Http.GetStreamAsync(url))
                await using (var dst = File.Create(download))
                {
                    // The client's time limit ends with the first byte, so each further piece gets one of its own.
                    var piece = new byte[1 << 17];
                    while (true)
                    {
                        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                        int n = await src.ReadAsync(piece, limit.Token);
                        if (n == 0) break;
                        await dst.WriteAsync(piece.AsMemory(0, n));
                    }
                }

                // The file is about to run as administrator: it has to be exactly what was published.
                if (_assetSha is not { } expected) throw new InvalidDataException("GitHub gives no checksum for this download");
                string actual;
                await using (var check = File.OpenRead(download))
                    actual = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(check));
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("the download is damaged or was changed (checksum mismatch)");

                string target = AppContext.BaseDirectory.TrimEnd('\\');
                string exe = Environment.ProcessPath ?? Path.Combine(target, "NotchHUD.exe");
                string? files = null;
                if (InstallKind == Kind.Zip)
                {
                    files = Path.Combine(work, "files");
                    ZipFile.ExtractToDirectory(download, files);
                    if (!File.Exists(Path.Combine(files, "NotchHUD.exe")))
                        throw new InvalidDataException("the download does not contain NotchHUD.exe");
                }
                string script = Path.Combine(work, "install.ps1");
                // With its mark at the front Windows PowerShell reads it as UTF-8; folders can have any letters in their names.
                File.WriteAllText(script, Script(InstallKind, download, files, target, exe, work, Environment.ProcessId, tag), new System.Text.UTF8Encoding(true));

                File.WriteAllText(Path.Combine(work, "expected.txt"), tag); // read at the next start, to tell whether it worked
                Log.Write($"update: installing {tag} ({InstallKind}) into {target}");
                Process.Start(new ProcessStartInfo
                {
                    // The whole path: by its name alone Windows would look for it in other folders first.
                    FileName = PowerShell,
                    WorkingDirectory = work,
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                State = "";
                ui.BeginInvoke(exit);
            }
            catch (Exception ex)
            {
                Failed("update install", ex);
                _reportLatest = true;
            }
        });
    }
}
