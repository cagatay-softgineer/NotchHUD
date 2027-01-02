using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace NotchHUD;

/// <summary>
/// One result of the sanity check. Level: 0 fine, 1 worth a look, 2 act now.
/// Fix says what to do in plain words; Link is where to find the download or
/// the explanation (a web page, or an ms-settings: page that opens Settings).
/// </summary>
public sealed record Finding(string Category, string Title, string Detail, int Level, string Fix = "", string Link = "", string LinkText = "");

/// <summary>One installed driver, for the inventory at the end of the report.</summary>
/// <param name="Date">Null when the maker wrote a symbolic one: Intel dates its chipset files 18 July 1968.</param>
public sealed record DriverInfo(string Device, string Class, string Provider, string Version, DateTime? Date, bool Signed, string Inf, string DeviceId = "", string[]? Ids = null);

/// <summary>A driver Windows Update would install.</summary>
public sealed record DriverOffer(string Title, string Id, string Class, string Provider, DateTime? Date);

public sealed class SanityReport
{
    public DateTime When { get; } = DateTime.Now;
    public List<(string Name, string Value)> System { get; } = new();
    public List<Finding> Findings { get; } = new();
    public List<DriverInfo> Drivers { get; } = new();
    public List<string> Skipped { get; } = new();
    /// <summary>Where the drivers, the BIOS and the manual of this PC are.</summary>
    public List<(string Name, string Url)> Links { get; } = new();
    /// <summary>What Windows Update would install. Null when it was not asked or did not answer.</summary>
    internal List<DriverOffer>? Offers { get; set; }
    public TimeSpan Took { get; set; }

    public int Count(int level) => Findings.Count(f => f.Level == level);

    public string Verdict =>
        Count(2) > 0 ? $"{Count(2)} problem{(Count(2) == 1 ? "" : "s")} to fix, {Count(1)} worth a look"
        : Count(1) > 0 ? $"No serious problems, {Count(1)} thing{(Count(1) == 1 ? "" : "s")} worth a look"
        : "Everything checked looks fine";

    // ------------------------------------------------------------ export

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"NotchHUD sanity check  {When:yyyy-MM-dd HH:mm}  (v{Updater.CurrentText}, took {Took.TotalSeconds:0} s)");
        sb.AppendLine(Verdict);
        if (Links.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("== Drivers and downloads for this PC");
            foreach (var (n, url) in Links) sb.AppendLine($"{n}: {url}");
        }
        sb.AppendLine();
        sb.AppendLine("== System");
        foreach (var (n, v) in System) sb.AppendLine($"{n,-18} {v}");
        foreach (int level in new[] { 2, 1, 0 })
        {
            var group = Findings.Where(f => f.Level == level).ToList();
            if (group.Count == 0) continue;
            sb.AppendLine();
            sb.AppendLine(level == 2 ? "== Fix these" : level == 1 ? "== Worth a look" : "== Fine");
            foreach (var f in group)
            {
                sb.AppendLine($"[{f.Category}] {f.Title}");
                if (f.Detail.Length > 0) sb.AppendLine("    " + f.Detail);
                if (f.Fix.Length > 0) sb.AppendLine("    Fix: " + f.Fix);
                if (f.Link.Length > 0) sb.AppendLine("    Link: " + f.Link);
            }
        }
        sb.AppendLine();
        sb.AppendLine($"== Drivers ({Drivers.Count})");
        foreach (var d in Drivers.OrderBy(d => d.Class).ThenBy(d => d.Device))
            sb.AppendLine($"{d.Class,-14} {Clip(d.Device, 50),-50} {Clip(d.Provider, 24),-24} {d.Version,-18} {d.Date:yyyy-MM-dd}{(d.Signed ? "" : "  UNSIGNED")}");
        if (Skipped.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("== Checks that could not run");
            foreach (var s in Skipped) sb.AppendLine("  " + s);
        }
        return sb.ToString();
    }

    public string ToHtml()
    {
        static string As(string s) => WebUtility.HtmlEncode(s); // as Windows calls it
        static string H(string s) => WebUtility.HtmlEncode(L.T(s)); // names of parts and drivers are not in the language file and stay as they are
        var sb = new StringBuilder();
        sb.Append("""
<!DOCTYPE html>
<html lang="LANGUAGE"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>NotchHUD: TITLE</title>
<style>
:root{color-scheme:light dark;--bg:#f6f6f8;--card:#fff;--ink:#1b1b1f;--dim:#666a73;--line:#e2e2e8;--bad:#d6334a;--warn:#c98200;--ok:#1f9d55;--link:#2f6fd6}
@media(prefers-color-scheme:dark){:root{--bg:#18181b;--card:#222226;--ink:#ececf0;--dim:#9a9ca6;--line:#34343a;--bad:#ff6b7f;--warn:#f2b441;--ok:#4cc97f;--link:#7aa7ff}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.5 "Segoe UI",system-ui,sans-serif}
main{max-width:1000px;margin:0 auto;padding:32px 20px 60px}h1{margin:0 0 4px;font-size:26px}h2{margin:34px 0 10px;font-size:18px}
.sub{color:var(--dim)}.verdict{margin:18px 0;padding:14px 18px;border-radius:10px;background:var(--card);border:1px solid var(--line);font-weight:600}
.counts{display:flex;gap:10px;flex-wrap:wrap;margin-top:8px}.pill{padding:3px 10px;border-radius:99px;font-size:13px;font-weight:600;border:1px solid var(--line)}
.p2{color:var(--bad)}.p1{color:var(--warn)}.p0{color:var(--ok)}
table{width:100%;border-collapse:collapse;background:var(--card);border:1px solid var(--line);border-radius:10px;overflow:hidden;font-size:14px}
th,td{text-align:left;padding:7px 10px;border-bottom:1px solid var(--line);vertical-align:top}th{color:var(--dim);font-weight:600;background:var(--bg)}
.f{background:var(--card);border:1px solid var(--line);border-left:4px solid var(--ok);border-radius:8px;padding:10px 14px;margin:8px 0}
.f.l2{border-left-color:var(--bad)}.f.l1{border-left-color:var(--warn)}.f .t{font-weight:600}.f .c{color:var(--dim);font-size:12px;text-transform:uppercase;letter-spacing:.04em}
.f .d{color:var(--dim)}.f .x{margin-top:4px}a{color:var(--link)}.uns{color:var(--bad);font-weight:600}
.go{display:flex;flex-wrap:wrap;gap:8px;list-style:none;padding:0;margin:0}.go a{display:block;padding:8px 14px;border-radius:8px;background:var(--card);border:1px solid var(--line);text-decoration:none;font-weight:600}
details summary{cursor:pointer;color:var(--dim);margin:8px 0}footer{margin-top:40px;color:var(--dim);font-size:13px}
</style></head><body><main>
""".Replace("LANGUAGE", L.Code).Replace("TITLE", H("Sanity check")));
        sb.Append($"<h1>{H("Sanity check")}</h1><div class=\"sub\">{H(When.ToString("dddd d MMMM yyyy, HH:mm", L.Dates))} · NotchHUD v{H(Updater.CurrentText)} · {H($"took {Took.TotalSeconds:0} s")}</div>");
        sb.Append($"<div class=\"verdict\">{H(Verdict)}<div class=\"counts\"><span class=\"pill p2\">{H($"{Count(2)} to fix")}</span><span class=\"pill p1\">{H($"{Count(1)} to look at")}</span><span class=\"pill p0\">{H($"{Count(0)} fine")}</span></div></div>");

        if (Links.Count > 0)
        {
            sb.Append($"<h2>{H("Drivers and downloads for this PC")}</h2><ul class=\"go\">");
            foreach (var (n, url) in Links) sb.Append($"<li><a href=\"{As(url)}\" target=\"_blank\" rel=\"noopener\">{H(n)}</a></li>");
            sb.Append("</ul>");
        }

        sb.Append($"<h2>{H("System")}</h2><table>");
        foreach (var (n, v) in System) sb.Append($"<tr><th style=\"width:180px\">{H(n)}</th><td>{H(v)}</td></tr>");
        sb.Append("</table>");

        foreach (int level in new[] { 2, 1, 0 })
        {
            var group = Findings.Where(f => f.Level == level).ToList();
            if (group.Count == 0) continue;
            string heading = level == 2 ? "Fix these" : level == 1 ? "Worth a look" : "Fine";
            if (level == 0) sb.Append($"<details><summary>{H($"{group.Count} checks passed")}</summary>");
            else sb.Append($"<h2 class=\"p{level}\">{H(heading)}</h2>");
            foreach (var f in group)
            {
                sb.Append($"<div class=\"f l{level}\"><div class=\"c\">{H(f.Category)}</div><div class=\"t\">{H(f.Title)}</div>");
                if (f.Detail.Length > 0) sb.Append($"<div class=\"d\">{H(f.Detail)}</div>");
                if (f.Fix.Length > 0) sb.Append($"<div class=\"x\"><b>{H("Fix")}:</b> {H(f.Fix)}</div>");
                if (f.Link.Length > 0) sb.Append($"<div class=\"x\"><a href=\"{H(f.Link)}\" target=\"_blank\" rel=\"noopener\">{H(f.LinkText.Length > 0 ? f.LinkText : f.Link)}</a></div>");
                sb.Append("</div>");
            }
            if (level == 0) sb.Append("</details>");
        }

        sb.Append($"<h2>{H("Drivers")} ({Drivers.Count})</h2><table><tr><th>{H("Class")}</th><th>{H("Device")}</th><th>{H("Provider")}</th><th>{H("Version")}</th><th>{H("Date")}</th><th></th></tr>");
        foreach (var d in Drivers.OrderBy(d => d.Class).ThenBy(d => d.Device))
            sb.Append($"<tr><td>{As(d.Class)}</td><td>{As(d.Device)}</td><td>{As(d.Provider)}</td><td>{As(d.Version)}</td><td>{d.Date:yyyy-MM-dd}</td><td>{(d.Signed ? "" : "<span class=\"uns\">" + H("unsigned") + "</span>")}</td></tr>");
        sb.Append("</table>");

        if (Skipped.Count > 0)
        {
            sb.Append($"<h2>{H("Checks that could not run")}</h2><ul>");
            foreach (var s in Skipped) sb.Append($"<li>{H(s)}</li>");
            sb.Append("</ul>");
        }
        sb.Append($"<footer>{H("Made by NotchHUD on this PC. Nothing was sent anywhere; links open only when you click them.")}</footer></main></body></html>");
        return sb.ToString();
    }

    static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}

/// <summary>
/// Looks over the whole PC for things that cause crashes, stutter and slowness:
/// devices without a working driver, unsigned or very old drivers, the graphics
/// driver's age, pending Windows and driver updates, crashes and hardware errors
/// in the event logs, disks, memory, missing game runtimes, display refresh
/// rate, network link speed, security and a few gaming settings. Every check
/// stands alone, so one that fails only lands in the "could not run" list.
/// Read-only: nothing on the PC is changed.
/// </summary>
static class SanityCheck
{
    const string DeviceErrors = "https://learn.microsoft.com/en-us/windows-hardware/drivers/install/device-manager-error-messages";
    const string VcRedist = "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist";
    const string DirectXRuntime = "https://www.microsoft.com/en-us/download/details.aspx?id=35";
    const string NvidiaSite = "https://www.nvidia.com/Download/index.aspx";
    const string Amd = "https://www.amd.com/en/support/download/drivers.html";
    const string Intel = "https://www.intel.com/content/www/us/en/support/detect.html";

    static string Search(string q) => "https://www.google.com/search?q=" + Uri.EscapeDataString(q);

    public static SanityReport Run(Sensors? sensors, bool online, Action<string>? progress)
    {
        var sw = Stopwatch.StartNew();
        var r = new SanityReport();
        void Step(string name, Action<SanityReport> check)
        {
            progress?.Invoke(name);
            try { check(r); }
            catch (Exception ex)
            {
                r.Skipped.Add($"{name}: {ex.Message}");
                Log.Write($"sanity: {name} failed: {ex.Message}");
            }
        }

        Step("System summary", SystemSummary);
        Step("Devices", ProblemDevices);
        Step("Drivers", Drivers);
        Step("Graphics driver", GraphicsDriver);
        Step("Windows Update", WindowsUpdate);
        if (online) Step("Driver updates on Windows Update", PendingUpdates);
        Step("Age of the drivers", OldDrivers);
        Step("Crashes and hardware errors", EventLogs);
        Step("Program crashes", AppCrashes);
        Step("Disks", Disks);
        Step("Memory", Memory);
        Step("Game runtimes", Runtimes);
        Step("Displays", Displays);
        Step("Network", Network);
        Step("Security", Security);
        Step("Gaming settings", GamingSettings);
        Step("BIOS", Bios);
        Step("Start-up and clutter", Clutter);
        if (sensors != null) Step("Sensors", rr => SensorHealth(rr, sensors));
        r.Took = sw.Elapsed;
        Log.Write($"sanity: done in {sw.Elapsed.TotalSeconds:0.0} s, {r.Count(2)} fix / {r.Count(1)} look / {r.Count(0)} fine");
        return r;
    }

    // ------------------------------------------------------------ helpers

    static IEnumerable<ManagementObject> Wmi(string query, string scope = @"root\cimv2")
    {
        using var searcher = new ManagementObjectSearcher(scope, query) { Options = { Timeout = TimeSpan.FromSeconds(30) } };
        foreach (ManagementObject o in searcher.Get()) yield return o;
    }

    static string S(ManagementBaseObject o, string prop)
    {
        try { return o[prop]?.ToString()?.Trim() ?? ""; } catch { return ""; }
    }

    static DateTime? WmiDate(ManagementBaseObject o, string prop)
    {
        string v = S(o, prop);
        if (v.Length < 8) return null;
        try { return ManagementDateTimeConverter.ToDateTime(v); }
        catch
        {
            return DateTime.TryParseExact(v[..8], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
        }
    }

    static object? Reg(string path, string name)
    {
        try { return Registry.GetValue(path, name, null); } catch { return null; }
    }

    static string Age(DateTime d, DateTime? today = null)
    {
        var days = ((today ?? DateTime.Now) - d).TotalDays;
        return days < 60 ? $"{days:0} days old" : days < 730 ? $"{days / 30.4:0} months old" : $"{days / 365.25:0.#} years old";
    }

    static int CountEvents(string log, string xpath)
    {
        var q = new EventLogQuery(log, PathType.LogName, xpath) { ReverseDirection = true };
        using var reader = new EventLogReader(q);
        int n = 0;
        for (var e = reader.ReadEvent(); e != null && n < 1000; e = reader.ReadEvent()) { e.Dispose(); n++; }
        return n;
    }

    static string Since(int days) => $"TimeCreated[timediff(@SystemTime) <= {days * 86_400_000L}]";

    // ------------------------------------------------------------ checks

    static void SystemSummary(SanityReport r)
    {
        foreach (var os in Wmi("SELECT Caption, Version, BuildNumber, LastBootUpTime, TotalVisibleMemorySize FROM Win32_OperatingSystem"))
        {
            object? ubr = Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR");
            object? display = Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion");
            r.System.Add(("Windows", $"{S(os, "Caption")} {display} (build {S(os, "BuildNumber")}{(ubr != null ? "." + ubr : "")})"));
            if (WmiDate(os, "LastBootUpTime") is DateTime boot)
            {
                var up = DateTime.Now - boot;
                r.System.Add(("Up since", $"{boot:yyyy-MM-dd HH:mm} ({up.Days} d {up.Hours} h)"));
                r.Findings.Add(up.TotalDays > 7
                    ? new Finding("Windows", $"Not restarted for {up.Days} days", "Long uptimes leave updates half-installed and let driver and memory leaks build up.", 1,
                        "Restart (not Shut down: with Fast Startup that does not reset the kernel).")
                    : new Finding("Windows", "Restarted recently", $"Up for {up.Days} d {up.Hours} h.", 0));
            }
        }
        foreach (var cpu in Wmi("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
            r.System.Add(("Processor", $"{S(cpu, "Name")} ({S(cpu, "NumberOfCores")} cores / {S(cpu, "NumberOfLogicalProcessors")} threads) · {Hardware.Cpu(S(cpu, "Name"), float.NaN).Describe()}"));
        foreach (var gpu in Wmi("SELECT Name, DriverVersion FROM Win32_VideoController"))
            r.System.Add(("Graphics", $"{S(gpu, "Name")} (driver {S(gpu, "DriverVersion")})" +
                (Hardware.IsIntegrated(S(gpu, "Name")) ? " · integrated" : " · " + Hardware.Gpu(S(gpu, "Name"), float.NaN).Describe())));
        foreach (var b in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
            r.System.Add(("Motherboard", $"{S(b, "Manufacturer")} {S(b, "Product")}"));
        var pc = PcModel.This;
        if (pc.Full.Length > 0 && !pc.Built) r.System.Add(("Computer", pc.Full + (pc.Kind.Length == 0 ? "" : " · " + pc.Kind))); // one built from parts is its motherboard, which is there already
        r.Links.Add((pc.SupportText, pc.Support));
        if (pc.BiosPage.Length > 0) r.Links.Add(("BIOS versions", pc.BiosPage));
        if (pc.ManualPage.Length > 0) r.Links.Add(("Manual", pc.ManualPage));
    }

    static readonly Dictionary<int, (string Meaning, string Fix)> ErrorCodes = new()
    {
        [1] = ("not configured correctly", "Update or reinstall the driver."),
        [3] = ("driver may be corrupted or the PC is low on memory", "Uninstall the device in Device Manager, restart, and install the latest driver."),
        [10] = ("cannot start", "Install the newest driver from the maker; if it began after an update, roll the driver back."),
        [12] = ("not enough free resources", "Disable a device it conflicts with, or update the BIOS."),
        [14] = ("needs a restart", "Restart the PC."),
        [18] = ("drivers need reinstalling", "Uninstall the device in Device Manager and scan for hardware changes."),
        [19] = ("registry information is damaged", "Uninstall and reinstall the driver; a System Restore point may help."),
        [21] = ("being removed", "Restart the PC."),
        [22] = ("disabled", "Enable it in Device Manager if you use it."),
        [24] = ("not present or not working", "Reseat or reconnect it, then reinstall the driver."),
        [28] = ("no driver installed", "Install the driver from the maker of the device or the PC/motherboard."),
        [31] = ("driver cannot load", "Install the newest driver for this exact device."),
        [32] = ("driver service disabled", "Reinstall the driver."),
        [37] = ("driver failed to initialise", "Reinstall or update the driver."),
        [39] = ("driver is corrupted or missing", "Reinstall the driver; if it keeps happening, check the disk."),
        [40] = ("driver registry entry is wrong", "Reinstall the driver."),
        [41] = ("driver loaded but cannot find the hardware", "Reseat the device and reinstall the driver."),
        [43] = ("Windows stopped it after it reported problems", "Update the driver; for a GPU check power cables."),
        [48] = ("driver blocked for known problems", "Get a newer driver from the maker."),
        [52] = ("driver signature cannot be verified", "Install a signed driver from the maker."),
    };

    static void ProblemDevices(SanityReport r)
    {
        int bad = 0;
        foreach (var d in Wmi("SELECT Name, ConfigManagerErrorCode, PNPDeviceID, HardwareID, PNPClass FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
        {
            int code = Convert.ToInt32(d["ConfigManagerErrorCode"] ?? 0);
            if (code == 45) continue; // not connected right now: remembered USB sticks and the like
            string name = S(d, "Name");
            string id = (d["HardwareID"] as string[])?.FirstOrDefault() ?? S(d, "PNPDeviceID");
            if (name.Length == 0) name = id;
            var (meaning, fix) = ErrorCodes.TryGetValue(code, out var m) ? m : ("has a problem", "Update or reinstall the driver.");
            if (id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) && code == 43)
            {
                // It did not even say what it is, so there is no driver to look for.
                r.Findings.Add(new Finding("Devices", $"{name}: {meaning}", $"Device Manager code {code} · {id}", 2,
                    "Unplug it, or try another port and cable. If nothing is plugged in, it is a part inside the PC, such as a laptop's camera or fingerprint reader: shut down, wait a minute and start again. A part that stays like this is usually loose or broken, and can be disabled in Device Manager.", DeviceErrors, "What device error codes mean"));
                bad++;
                continue;
            }
            int level = code is 22 or 14 or 21 ? 1 : 2;
            r.Findings.Add(new Finding("Devices", $"{name}: {meaning}", $"Device Manager code {code} · {id}", level, fix,
                code == 22 ? DeviceErrors : Search($"{id} driver"), code == 22 ? "What device error codes mean" : "Search for this device's driver"));
            bad++;
        }
        if (bad == 0) r.Findings.Add(new Finding("Devices", "Every device has a working driver", "No device in Device Manager reports a problem.", 0));
    }

    static void Drivers(SanityReport r)
    {
        foreach (var d in Wmi("SELECT DeviceName, DeviceClass, DriverProviderName, DriverVersion, DriverDate, IsSigned, InfName, DeviceID FROM Win32_PnPSignedDriver"))
        {
            string name = S(d, "DeviceName"), inf = S(d, "InfName"), id = S(d, "DeviceID");
            if (name.Length == 0) continue;
            var (date, ids) = Installed(id);
            r.Drivers.Add(new DriverInfo(name, S(d, "DeviceClass"), S(d, "DriverProviderName"), S(d, "DriverVersion"), RealDate(date ?? WmiDate(d, "DriverDate")),
                d["IsSigned"] is not bool b || b || Signature.Of(inf) != false, inf, id, ids));
        }

        // Unsigned drivers are rare on modern Windows and a common cause of blue screens.
        foreach (var d in r.Drivers.Where(d => !d.Signed).GroupBy(d => d.Inf + d.Version).Select(g => g.First()))
            r.Findings.Add(new Finding("Drivers", $"Unsigned driver: {d.Device}", $"{d.Provider} {d.Version} ({d.Inf})", 2,
                "Replace it with a signed driver from the maker, or remove the program that installed it.", Search($"{d.Device} driver download")));
        if (r.Drivers.All(d => d.Signed)) r.Findings.Add(new Finding("Drivers", "Every driver is signed", $"{r.Drivers.Count} drivers checked.", 0));

        int third = r.Drivers.Count(d => !Microsofts(d.Provider));
        r.System.Add(("Drivers", $"{r.Drivers.Count} installed, {third} from other makers than Microsoft"));
    }

    static bool Microsofts(string provider) => provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The date of the driver of a device, and the numbers the device goes by. Windows keeps the date as a number here; the list of
    /// drivers it gives to programs swaps day and month on some PCs (7 December for a driver of 12 July).
    /// </summary>
    static (DateTime?, string[]?) Installed(string deviceId)
    {
        try
        {
            using var device = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{deviceId}");
            var ids = (device?.GetValue("HardwareID") as string[] ?? Array.Empty<string>()).Concat(device?.GetValue("CompatibleIDs") as string[] ?? Array.Empty<string>()).ToArray();
            using var driver = device?.GetValue("Driver") is string key ? Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Class\{key}") : null;
            return (driver?.GetValue("DriverDateData") is byte[] { Length: 8 } raw ? DateTime.FromFileTimeUtc(BitConverter.ToInt64(raw)).Date : null, ids);
        }
        catch { return (null, null); }
    }

    /// <summary>Null for a date that says nothing about age. Intel writes 18 July 1968, the day it was founded, so that its own files never win over others.</summary>
    internal static DateTime? RealDate(DateTime? d) => d is { Year: >= 2000 } ? d : null;

    /// <summary>
    /// Third-party drivers for the parts that matter most, years old. Age alone is no fault: PC makers often stay with one version for the
    /// life of a model. So they are one line, and only worth a look when nothing could be compared.
    /// </summary>
    internal static void OldDrivers(SanityReport r)
    {
        var important = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "NET", "MEDIA", "SCSIADAPTER", "HDC", "BLUETOOTH", "SYSTEM", "USB" };
        var old = r.Drivers
            .Where(d => important.Contains(d.Class) && d.Date is DateTime dt && (r.When - dt).TotalDays > 3 * 365 && !Microsofts(d.Provider) && d.Provider.Length > 0)
            .GroupBy(d => d.Provider + "|" + d.Version).Select(g => g.First()).OrderBy(d => d.Date).ToList();
        if (old.Count == 0)
        {
            if (r.Drivers.Count > 0) r.Findings.Add(new Finding("Drivers", "No important driver is over 3 years old", "Network, audio, storage, chipset and USB.", 0));
            return;
        }
        string names = string.Join(" · ", old.Take(12).Select(d => $"{d.Device} {d.Version} ({d.Date:yyyy-MM})")) + (old.Count > 12 ? " …" : "");
        string title = $"{old.Count} driver{(old.Count == 1 ? " is" : "s are")} over 3 years old";
        r.Findings.Add(r.Offers != null
            ? new Finding("Drivers", $"{title}, and Windows Update has nothing newer", names, 0, "Nothing to do while sound, network and sleep work. Otherwise compare them with the page for this PC.", PcModel.This.Support, PcModel.This.SupportText)
            : new Finding("Drivers", title, names, 1, "Age alone is no fault. Compare the versions with the page for this PC; a newer one is worth it when there is stutter, crackling sound or a network that drops.", PcModel.This.Support, PcModel.This.SupportText));
    }

    static string ClassName(string c) => c.ToUpperInvariant() switch
    {
        "NET" => "network", "MEDIA" => "audio", "SCSIADAPTER" or "HDC" => "storage", "BLUETOOTH" => "Bluetooth",
        "SYSTEM" => "chipset", "USB" => "USB", _ => c.ToLowerInvariant(),
    };

    static void GraphicsDriver(SanityReport r)
    {
        foreach (var g in Wmi("SELECT Name, DriverVersion, DriverDate, AdapterCompatibility, PNPDeviceID FROM Win32_VideoController"))
        {
            string name = S(g, "Name"), vendor = S(g, "AdapterCompatibility"), pnp = S(g, "PNPDeviceID");
            if (pnp.StartsWith("ROOT", StringComparison.OrdinalIgnoreCase) || name.Contains("Remote", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || name.Contains("Parsec", StringComparison.OrdinalIgnoreCase))
                continue; // virtual displays from remote desktop tools

            if (name.Contains("Basic Display", StringComparison.OrdinalIgnoreCase) || name.Contains("Basic Render", StringComparison.OrdinalIgnoreCase))
            {
                r.Findings.Add(new Finding("Graphics", "No graphics driver installed", $"{name} is Windows' fallback: no 3D acceleration, games will not run properly.", 2,
                    "Install the driver for your graphics card.", Search($"{pnp} graphics driver"), "Search for this card's driver"));
                continue;
            }

            (string link, string site) = Vendor(name + " " + vendor) switch
            {
                "nvidia" => (NvidiaSite, "NVIDIA driver downloads"),
                "amd" => (Amd, "AMD driver downloads"),
                "intel" => (Intel, "Intel Driver & Support Assistant"),
                _ => (Search($"{name} driver"), "Search for this card's driver"),
            };
            var date = RealDate(Installed(pnp).Item1 ?? WmiDate(g, "DriverDate"));
            r.Findings.Add(JudgeGraphics(name, S(g, "DriverVersion"), date, r.When, link, site));
            if (r.Links.All(l => l.Url != link)) r.Links.Add((site, link));
        }
    }

    /// <summary>What to say about a graphics driver: against the newest one known for the card, otherwise by its age.</summary>
    internal static Finding JudgeGraphics(string name, string version, DateTime? date, DateTime today, string link, string site)
    {
        string own = Nvidia(version) is { Length: > 0 } number && name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? number : "";
        string detail = $"Driver {(own.Length > 0 ? own : version)}{(date is DateTime dd ? $", {dd:yyyy-MM-dd} ({Age(dd, today)})" : "")}.";
        double days = date is DateTime d2 ? (today - d2).TotalDays : 0;
        var part = Hardware.Gpu(name, float.NaN);
        const string Get = "Download the newest driver from the maker; for a laptop, the PC maker's page may carry the tested one.";

        if (own.Length > 0 && ComputerList.Current.Driver(name) is { } known && Version.TryParse(own, out var have) && Version.TryParse(known.Version, out var newest))
        {
            if (have >= newest) return new Finding("Graphics", $"{name}: driver is up to date", detail, 0, "", link, site);
            bool far = date is not DateTime mine || !DateTime.TryParse(known.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var theirs) || (theirs - mine).TotalDays > 90;
            return new Finding("Graphics", $"{name}: a newer driver is out, {known.Version}", detail + $" The newer one is from {known.Date}.", far ? 1 : 0, far ? Get : "", link, site);
        }
        if (part.Known is { LegacyDriver: true } && days <= 730)
            return new Finding("Graphics", $"{name}: driver is fine for this card", detail + $" {part.Known!.Family} cards only get occasional fixes now, no tuning for new games, so an older date is normal.", 0, "", link, site);
        if (days > (Hardware.IsIntegrated(name) ? 730 : 270))
            return new Finding("Graphics", $"{name}: driver is {Age(date!.Value, today)}", detail + " New games are tuned for recent drivers, and old ones miss bug and crash fixes.", 1, Get, link, site);
        // Without a list of versions nobody can say "current": only that it is not old.
        return new Finding("Graphics", date == null ? $"{name}: driver installed" : days <= 90 ? $"{name}: driver is recent" : $"{name}: driver is {Age(date.Value, today)}",
            detail + (days > 90 ? " There may be a newer one. It is worth a look when a new game misbehaves." : ""), 0, "", link, site);
    }

    /// <summary>"610.78" for 32.0.16.1078: NVIDIA's own number is in the last five digits.</summary>
    internal static string Nvidia(string version)
    {
        string digits = version.Count(c => c == '.') == 3 ? version.Replace(".", "") : "";
        return digits.Length >= 5 && digits.All(char.IsDigit) ? $"{digits[^5..^2]}.{digits[^2..]}" : "";
    }

    static string Vendor(string s) =>
        s.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? "nvidia"
        : s.Contains("AMD", StringComparison.OrdinalIgnoreCase) || s.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || s.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase) ? "amd"
        : s.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "intel" : "";

    static void WindowsUpdate(SanityReport r)
    {
        if (Reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\wuauserv", "Start") is int start && start == 4)
            r.Findings.Add(new Finding("Windows", "Windows Update service is disabled", "No security fixes or driver updates arrive.", 2,
                "Set the Windows Update service back to Manual in services.msc, or undo the tweak tool that disabled it.", "ms-settings:windowsupdate", "Open Windows Update"));

        bool pending = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired") != null
                    || Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") != null;
        if (pending)
            r.Findings.Add(new Finding("Windows", "An update is waiting for a restart", "Half-installed updates can make drivers and games misbehave.", 1, "Restart the PC.",
                "ms-settings:windowsupdate", "Open Windows Update"));

        DateTime? last = null;
        foreach (var q in Wmi("SELECT HotFixID, InstalledOn FROM Win32_QuickFixEngineering"))
        {
            if (DateTime.TryParse(S(q, "InstalledOn"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
                && (last == null || d > last)) last = d;
        }
        if (last is DateTime l)
        {
            r.System.Add(("Last update", $"{l:yyyy-MM-dd}"));
            r.Findings.Add((DateTime.Now - l).TotalDays > 60
                ? new Finding("Windows", $"Last Windows update installed {Age(l)}", "Monthly security and stability fixes are missing.", 1,
                    "Run Windows Update and install everything offered, including optional driver updates you trust.", "ms-settings:windowsupdate", "Open Windows Update")
                : new Finding("Windows", "Windows is updated", $"Last update installed {l:yyyy-MM-dd}.", 0));
        }
    }

    /// <summary>Asks Windows Update which updates (drivers included) are waiting. Contacts Microsoft's update service.</summary>
    static void PendingUpdates(SanityReport r)
    {
        var found = new List<(string Title, DriverOffer? Driver)>();
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var type = Type.GetTypeFromProgID("Microsoft.Update.Session") ?? throw new InvalidOperationException("Windows Update agent not available");
                dynamic session = Activator.CreateInstance(type)!;
                dynamic searcher = session.CreateUpdateSearcher();
                searcher.Online = true;
                dynamic result = searcher.Search("IsInstalled=0 and IsHidden=0");
                int n = result.Updates.Count;
                for (int i = 0; i < n; i++)
                {
                    dynamic u = result.Updates.Item(i);
                    string title = (string)u.Title;
                    DriverOffer? offer = null;
                    if ((int)u.Type == 2)
                        try { offer = new DriverOffer(title, (string)(u.DriverHardwareID ?? ""), (string)(u.DriverClass ?? ""), (string)(u.DriverProvider ?? ""), (DateTime?)u.DriverVerDate); }
                        catch { offer = new DriverOffer(title, "", "", "", null); }
                    found.Add((title, offer));
                }
            }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        if (!t.Join(TimeSpan.FromSeconds(120))) throw new TimeoutException("Windows Update did not answer within 2 minutes");
        if (error != null) throw error;

        r.Offers = found.Where(f => f.Driver != null).Select(f => f.Driver!).ToList();
        // Defender signature updates install themselves several times a day; not worth a line.
        var other = found.Where(f => f.Driver == null && !f.Title.Contains("Security Intelligence Update", StringComparison.OrdinalIgnoreCase)).ToList();
        string bios = "";
        DateTime? biosDate = null;
        foreach (var b in Wmi("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS")) (bios, biosDate) = (S(b, "SMBIOSBIOSVersion"), WmiDate(b, "ReleaseDate"));
        r.Findings.AddRange(JudgeOffers(r.Offers, r.Drivers, bios, biosDate, SystemFirmware()));
        if (other.Count > 0)
            r.Findings.Add(new Finding("Windows", $"{other.Count} Windows update{(other.Count == 1 ? "" : "s")} not installed yet",
                string.Join(" · ", other.Take(5).Select(o => o.Title)) + (other.Count > 5 ? " …" : ""), 1,
                "Install them from Windows Update.", "ms-settings:windowsupdate", "Open Windows Update"));
        if (found.Count == 0)
            r.Findings.Add(new Finding("Driver updates", "Windows Update has nothing waiting", "No pending Windows or driver updates.", 0));
    }

    /// <summary>The number the PC's own firmware goes by, as opposed to that of a dock or a drive.</summary>
    static string SystemFirmware()
    {
        try
        {
            using var all = Registry.LocalMachine.OpenSubKey(@"HARDWARE\UEFI\ESRT");
            foreach (string id in all?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                using var one = all!.OpenSubKey(id);
                if (one?.GetValue("Type") is int and 1 && id.Trim('{', '}', '0', '-').Length > 0) return id;
            }
        }
        catch { }
        return "";
    }

    /// <summary>What Windows Update offers, against what is installed. It also offers versions that are older than the installed one, and a BIOS that is in use already.</summary>
    internal static List<Finding> JudgeOffers(List<DriverOffer> offers, List<DriverInfo> installed, string bios, DateTime? biosDate, string systemFirmware)
    {
        const string How = "Settings › Windows Update › Advanced options › Optional updates › Driver updates. Prefer the maker's own driver for graphics cards.";
        const string Page = "ms-settings:windowsupdate-optionalupdates", PageText = "Open optional updates";
        var list = new List<Finding>();
        var useless = new List<string>();
        foreach (var o in offers)
        {
            var (newer, have) = Compare(o, installed, bios, biosDate, systemFirmware);
            if (newer == false) useless.Add($"{o.Title}: {have}");
            else if (list.Count >= 15) continue;
            else if (newer == true) list.Add(new Finding("Driver updates", $"Driver update available: {o.Title}", have.Length > 0 ? $"Offered by Windows Update. Installed is {have}." : "Offered by Windows Update.", 1, How, Page, PageText));
            else if (o.Class.Equals("Firmware", StringComparison.OrdinalIgnoreCase))
                list.Add(new Finding("Driver updates", $"Windows Update offers firmware: {o.Title}", $"NotchHUD cannot tell whether it is newer than what is installed.{(bios.Length > 0 ? $" The BIOS in use is {bios}{(biosDate is DateTime d ? $" from {d:yyyy-MM-dd}" : "")}." : "")}", 1,
                    "Compare it with the page for this PC first, and install firmware only with the charger plugged in.", PcModel.This.Support, PcModel.This.SupportText));
            else list.Add(new Finding("Driver updates", $"Windows Update offers a driver: {o.Title}", "NotchHUD could not compare it with what is installed.", 1, "Install it only when the device gives trouble. " + How, Page, PageText));
        }
        if (useless.Count > 0)
            list.Add(new Finding("Driver updates", $"{useless.Count} offer{(useless.Count == 1 ? "" : "s")} of Windows Update {(useless.Count == 1 ? "is" : "are")} not needed", string.Join(" · ", useless), 0,
                "Leave them out: what is installed is the same or newer.", Page, PageText));
        return list;
    }

    /// <summary>True when the offer is newer, false when it is not, null when nobody can tell. With what is installed, in words.</summary>
    internal static (bool? Newer, string Have) Compare(DriverOffer o, List<DriverInfo> installed, string bios, DateTime? biosDate, string systemFirmware)
    {
        string number = System.Text.RegularExpressions.Regex.Matches(o.Title, @"\d+(\.\d+){1,3}").LastOrDefault()?.Value ?? "";
        if (o.Class.Equals("Firmware", StringComparison.OrdinalIgnoreCase))
        {
            // MSI writes BIOS E15K1IMS.114 as 1.0.1.4, Dell 1.23.0 as 0.1.23.0: the same digits once the zeros between them are gone.
            string tail = bios.All(c => char.IsDigit(c) || c == '.') ? bios : bios[(bios.LastIndexOf('.') + 1)..];
            static string Bare(string v) => string.Concat(v.Split('.').Select(p => p.TrimStart('0')));
            string now = $"BIOS {bios}{(biosDate is DateTime d ? $" from {d:yyyy-MM-dd}" : "")} is installed";
            if (Bare(tail).Length >= 2 && tail.All(c => char.IsDigit(c) || c == '.') && Bare(number) == Bare(tail)) return (false, now);
            bool own = systemFirmware.Length > 0 && o.Id.Contains(systemFirmware, StringComparison.OrdinalIgnoreCase);
            return own && o.Date is DateTime offered && biosDate is DateTime has && offered <= has ? (false, now) : (null, "");
        }
        static string Maker(string p) => p.Split(' ', ',', '(')[0];
        // Only the same kind of package for the same device from the same maker counts up the same way.
        var same = installed.Where(d => o.Id.Length > 0 && d.Class.Equals(o.Class, StringComparison.OrdinalIgnoreCase) && Maker(d.Provider).Equals(Maker(o.Provider), StringComparison.OrdinalIgnoreCase)
            && d.Ids?.Contains(o.Id, StringComparer.OrdinalIgnoreCase) == true).Select(d => Version.TryParse(d.Version, out var v) ? v : null).Where(v => v != null).ToList();
        if (same.Count == 0 || !Version.TryParse(number, out var offer)) return (null, "");
        return offer > same.Min() ? (true, same.Min()!.ToString()) : (false, $"{same.Min()} is installed");
    }

    static void EventLogs(SanityReport r)
    {
        int bsod = CountEvents("System", $"*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and EventID=1001 and {Since(30)}]]");
        int power = CountEvents("System", $"*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and {Since(30)}]]");
        int whea = CountEvents("System", $"*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3) and {Since(30)}]]");
        int tdr = CountEvents("System", $"*[System[Provider[@Name='Display'] and EventID=4101 and {Since(30)}]]");
        int disk = CountEvents("System", $"*[System[((Provider[@Name='disk'] and (EventID=7 or EventID=51 or EventID=153)) or (Provider[@Name='Ntfs'] and EventID=55)) and {Since(30)}]]");
        int dumps = 0;
        try
        {
            var dir = new DirectoryInfo(@"C:\Windows\Minidump");
            if (dir.Exists) dumps = dir.GetFiles("*.dmp").Count(f => (DateTime.Now - f.LastWriteTime).TotalDays <= 30);
        }
        catch { }

        if (bsod > 0 || dumps > 0)
            r.Findings.Add(new Finding("Stability", $"{Math.Max(bsod, dumps)} blue screen{(Math.Max(bsod, dumps) == 1 ? "" : "s")} in the last 30 days",
                "Blue screens are almost always a driver, overclock/XMP or failing RAM.", 2,
                "Open the dumps in C:\\Windows\\Minidump with WinDbg or BlueScreenView to see the driver to blame; update it. Undo overclocks and test RAM with Windows Memory Diagnostic.",
                "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2", "Bug check code reference"));
        if (power > Math.Max(bsod, dumps))
            r.Findings.Add(new Finding("Stability", $"{power} unexpected shutdown{(power == 1 ? "" : "s")} in the last 30 days",
                "Kernel-Power 41: the PC lost power or reset without shutting down (also counts held power buttons).", power >= 3 ? 2 : 1,
                "If it happens under game load: check PSU capacity and cables, temperatures, and undo overclocks or undervolts.",
                Search("Kernel-Power 41 under load causes"), "Common causes of Kernel-Power 41"));
        if (whea > 0)
            r.Findings.Add(new Finding("Stability", $"{whea} hardware error{(whea == 1 ? "" : "s")} (WHEA) in the last 30 days",
                "The processor, memory or PCIe bus reported a corrected or fatal error.", 2,
                "Undo CPU/RAM overclocks and XMP/EXPO to test, update the BIOS and chipset driver; a PCIe error often means a GPU or NVMe seated badly.",
                Search("WHEA-Logger event fix"), "What WHEA errors mean"));
        if (tdr > 0)
            r.Findings.Add(new Finding("Graphics", $"Graphics driver reset {tdr} time{(tdr == 1 ? "" : "s")} in the last 30 days",
                "The GPU stopped responding and Windows restarted its driver (black screen or game crash).", tdr >= 3 ? 2 : 1,
                "Do a clean install of the newest graphics driver (DDU in safe mode helps), remove GPU overclocks, check power cables.",
                Search("Display driver stopped responding and has recovered fix"), "Fixes for driver resets"));
        if (disk > 0)
            r.Findings.Add(new Finding("Disks", $"{disk} disk error{(disk == 1 ? "" : "s")} in the last 30 days",
                "Bad blocks, I/O errors or file-system damage were logged.", 2,
                "Back up now, run chkdsk /scan, and check the drive's health with CrystalDiskInfo or the maker's tool. Reseat SATA cables.",
                Search("disk event 7 51 153 ntfs 55 fix"), "What these disk errors mean"));
        if (bsod + power + whea + tdr + disk + dumps == 0)
            r.Findings.Add(new Finding("Stability", "No crashes or hardware errors in the last 30 days", "No blue screens, unexpected shutdowns, WHEA, GPU resets or disk errors.", 0));
    }

    static void AppCrashes(SanityReport r)
    {
        var q = new EventLogQuery("Application", PathType.LogName,
            $"*[System[Provider[@Name='Application Error'] and EventID=1000 and {Since(14)}]]") { ReverseDirection = true };
        var byModule = new Dictionary<string, (int Count, HashSet<string> Apps)>(StringComparer.OrdinalIgnoreCase);
        using (var reader = new EventLogReader(q))
        {
            int n = 0;
            for (var e = reader.ReadEvent(); e != null && n < 500; e = reader.ReadEvent(), n++)
            {
                using (e)
                {
                    var p = e.Properties;
                    if (p.Count < 4) continue;
                    string app = p[0].Value?.ToString() ?? "?", module = p[3].Value?.ToString() ?? "?";
                    if (!byModule.TryGetValue(module, out var v)) v = (0, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    v.Apps.Add(app);
                    byModule[module] = (v.Count + 1, v.Apps);
                }
            }
        }
        // A driver DLL crashing in several programs points at the driver, not the programs.
        foreach (var (module, (count, apps)) in byModule.OrderByDescending(x => x.Value.Count).Take(6))
        {
            string? driver = DriverModule(module);
            int level = (driver != null && count >= 2) || count >= 5 ? 2 : 1;
            r.Findings.Add(new Finding("Program crashes", $"{module} crashed {count} time{(count == 1 ? "" : "s")} in 14 days",
                $"In: {string.Join(", ", apps.Take(5))}{(apps.Count > 5 ? " …" : "")}" + (driver != null ? $". {module} belongs to the {driver}." : "."), level,
                driver != null ? $"Clean-install the newest {driver}." : module.Equals("ntdll.dll", StringComparison.OrdinalIgnoreCase) || module.Equals("KERNELBASE.dll", StringComparison.OrdinalIgnoreCase)
                    ? "A generic Windows module: the program itself is at fault. Update or repair it; verify game files in the launcher."
                    : "Update or reinstall the program; verify game files in the launcher.",
                Search($"{module} crash fix"), $"Search fixes for {module}"));
        }
        if (byModule.Count == 0) r.Findings.Add(new Finding("Program crashes", "No program crashes in the last 14 days", "", 0));
    }

    static string? DriverModule(string m) => Explain.DriverOf(m);

    /// <summary>
    /// 2 when a drive is about to cause trouble, 1 when it is time to tidy up. By space as well as by share: 15% of a small drive is gone
    /// with one game, 15% of a large one is not.
    /// </summary>
    internal static int Full(double free, double total, bool system)
    {
        double share = free / total;
        return share < .05 || system && free < 20e9 ? 2 : share < .10 || share < .20 && free < 75e9 ? 1 : 0;
    }

    static void Disks(SanityReport r)
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            double freePct = 100.0 * d.AvailableFreeSpace / d.TotalSize;
            string detail = $"{d.AvailableFreeSpace / 1e9:0} GB free of {d.TotalSize / 1e9:0} GB ({freePct:0}%).";
            bool system = d.Name.StartsWith(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:", StringComparison.OrdinalIgnoreCase);
            int full = Full(d.AvailableFreeSpace, d.TotalSize, system);
            if (full == 2)
                r.Findings.Add(new Finding("Disks", $"Drive {d.Name} is almost full", detail + (system ? " Windows needs room for updates, the page file and shader caches." : " Games patch badly and SSDs slow down when full."), 2,
                    "Free space with Storage Sense / Disk Cleanup (incl. system files), uninstall unused games, clear old shader caches.", "ms-settings:storagesense", "Open Storage settings"));
            else if (full == 1)
                r.Findings.Add(new Finding("Disks", $"Drive {d.Name} is getting full", detail, 1, "Keep at least 10% free, and room for the next big game or update.", "ms-settings:storagesense", "Open Storage settings"));
            else
                r.Findings.Add(new Finding("Disks", $"Drive {d.Name} has room", detail, 0));
        }

        try
        {
            foreach (var p in Wmi("SELECT FriendlyName, HealthStatus, MediaType, BusType, Size FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
            {
                string name = S(p, "FriendlyName");
                int health = Convert.ToInt32(p["HealthStatus"] ?? 0);
                string media = S(p, "MediaType") switch { "3" => "HDD", "4" => "SSD", _ => "disk" };
                double gb = Convert.ToDouble(p["Size"] ?? 0) / 1e9;
                r.System.Add(("Disk", $"{name} ({media}, {gb:0} GB)"));
                if (health == 1)
                    r.Findings.Add(new Finding("Disks", $"{name} reports a warning", "Windows storage health says Warning (wear or SMART threshold).", 2,
                        "Back up now and check it with CrystalDiskInfo or the maker's SSD tool; plan a replacement.", Search($"{name} firmware update health tool")));
                else if (health == 2)
                    r.Findings.Add(new Finding("Disks", $"{name} is failing", "Windows storage health says Unhealthy.", 2,
                        "Back up immediately and replace the drive.", Search($"{name} warranty replacement")));
                else
                    r.Findings.Add(new Finding("Disks", $"{name} is healthy", $"{media}, {gb:0} GB.", 0));
            }
        }
        catch (ManagementException) { r.Skipped.Add("Disk health: the storage WMI provider is not available"); }
    }

    static void Memory(SanityReport r)
    {
        long total = 0;
        int sticks = 0;
        var speeds = new List<int>();
        foreach (var m in Wmi("SELECT Capacity, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber FROM Win32_PhysicalMemory"))
        {
            total += Convert.ToInt64(m["Capacity"] ?? 0L);
            sticks++;
            int cfg = Convert.ToInt32(m["ConfiguredClockSpeed"] ?? 0);
            if (cfg > 0) speeds.Add(cfg);
        }
        double gb = total / 1073741824.0;
        string speed = speeds.Count > 0 ? $", {speeds.Min()} MT/s" : "";
        r.System.Add(("Memory", $"{gb:0} GB in {sticks} module{(sticks == 1 ? "" : "s")}{speed}"));
        if (gb > 0 && gb < 15)
            r.Findings.Add(new Finding("Memory", $"Only {gb:0} GB of RAM", "Many current games want 16 GB; with less they stutter while Windows swaps.", 1,
                "Close browsers while playing, or add RAM."));
        if (sticks == 1 && gb >= 8)
            r.Findings.Add(new Finding("Memory", "One memory module: single channel", "One stick runs in single channel, roughly half the memory bandwidth; CPU-bound games and integrated graphics lose noticeably.", 1,
                "Add a matching second module (if it is not soldered memory)."));
        int pagefiles = Wmi("SELECT Name FROM Win32_PageFileUsage").Count();
        bool auto = Wmi("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem").Any(c => c["AutomaticManagedPagefile"] is true);
        if (pagefiles == 0 && !auto)
            r.Findings.Add(new Finding("Memory", "The page file is turned off", "Without one, games crash with out-of-memory errors even with free RAM, and no crash dumps are written.", 2,
                "System Properties › Advanced › Performance › Virtual memory: set 'Automatically manage'.", Search("Windows 11 enable page file automatically manage")));
        if (gb >= 15 && sticks != 1 && pagefiles + (auto ? 1 : 0) > 0)
            r.Findings.Add(new Finding("Memory", "Memory setup looks fine", $"{gb:0} GB{speed}, page file on.", 0));
    }

    static void Runtimes(SanityReport r)
    {
        bool x64 = Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\X64", "Installed") is int a && a == 1;
        bool x86 = Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\X86", "Installed") is int b && b == 1;
        string ver = Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\X64", "Version") as string ?? "";
        if (!x64 || !x86)
            r.Findings.Add(new Finding("Runtimes", $"Visual C++ 2015–2022 runtime missing ({(!x64 && !x86 ? "x64 and x86" : !x64 ? "x64" : "x86")})",
                "Games and launchers fail with 'MSVCP140.dll / VCRUNTIME140.dll was not found' without it.", 2,
                "Install both the x64 and the x86 package of the latest Visual C++ Redistributable.", VcRedist, "Microsoft Visual C++ Redistributable downloads"));
        else
            r.Findings.Add(new Finding("Runtimes", "Visual C++ runtime installed", $"x64 and x86 {ver}.", 0, "", VcRedist, "Latest version"));

        bool dx = File.Exists(Path.Combine(Environment.SystemDirectory, "d3dx9_43.dll"))
               && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "d3dx9_43.dll"));
        r.Findings.Add(dx
            ? new Finding("Runtimes", "Legacy DirectX runtime installed", "D3DX9/10/11 and XAudio 2.7 for older games.", 0)
            : new Finding("Runtimes", "Legacy DirectX 9–11 runtime not installed", "Older games (roughly pre-2015) fail with 'd3dx9_43.dll' or 'xinput1_3.dll was not found'.", 1,
                "Install the DirectX End-User Runtime; it only adds the old helper libraries and does not change DirectX 12.", DirectXRuntime, "DirectX End-User Runtime"));
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

    static void Displays(SanityReport r)
    {
        foreach (var screen in Screen.AllScreens)
        {
            var cur = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (!EnumDisplaySettings(screen.DeviceName, -1, ref cur)) continue;
            int best = cur.dmDisplayFrequency;
            var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            for (int i = 0; i < 2000 && EnumDisplaySettings(screen.DeviceName, i, ref mode); i++)
                if (mode.dmPelsWidth == cur.dmPelsWidth && mode.dmPelsHeight == cur.dmPelsHeight && mode.dmDisplayFrequency > best)
                    best = mode.dmDisplayFrequency;
            string label = $"{screen.DeviceName.TrimStart('\\', '.')} ({cur.dmPelsWidth}×{cur.dmPelsHeight})";
            r.System.Add(("Display", $"{label} at {cur.dmDisplayFrequency} Hz{(screen.Primary ? ", main" : "")}"));
            if (best > cur.dmDisplayFrequency + 5)
                r.Findings.Add(new Finding("Displays", $"{label} runs at {cur.dmDisplayFrequency} Hz but supports {best} Hz",
                    "A very common miss after a new monitor or driver install: games feel less smooth than they should.", 2,
                    $"Settings › Display › Advanced display › Choose a refresh rate: {best} Hz. Use DisplayPort or an HDMI 2.x cable.", "ms-settings:display-advanced", "Open Advanced display"));
            else
                r.Findings.Add(new Finding("Displays", $"{label} runs at its best refresh rate", $"{cur.dmDisplayFrequency} Hz.", 0));
        }
    }

    static void Network(SanityReport r)
    {
        foreach (var n in Wmi("SELECT Name, NetConnectionID, Speed, NetEnabled, PhysicalAdapter, AdapterTypeId FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE AND NetEnabled = TRUE"))
        {
            string name = S(n, "Name");
            if (name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase) || name.Contains("Wireless", StringComparison.OrdinalIgnoreCase)
                || name.Contains("WLAN", StringComparison.OrdinalIgnoreCase) || name.Contains("WiFi", StringComparison.OrdinalIgnoreCase)
                || name.Contains("802.11", StringComparison.OrdinalIgnoreCase) || name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)) continue;
            double mbps = Convert.ToDouble(n["Speed"] ?? 0d) / 1e6;
            if (mbps <= 0) continue;
            r.System.Add(("Network", $"{name}: {mbps:0} Mbit/s"));
            if (mbps <= 100)
                r.Findings.Add(new Finding("Network", $"Ethernet linked at only {mbps:0} Mbit/s", $"{name} should reach 1000 Mbit/s or more; 100 almost always means a damaged cable or a cable with only 4 wires.", 1,
                    "Swap the cable (Cat5e or better), try another router port, update the network driver."));
            else
                r.Findings.Add(new Finding("Network", $"Ethernet linked at {mbps:0} Mbit/s", name, 0));
        }
    }

    static void Security(SanityReport r)
    {
        var products = new List<(string Name, bool On, bool Current)>();
        try
        {
            foreach (var a in Wmi("SELECT displayName, productState FROM AntiVirusProduct", @"root\SecurityCenter2"))
            {
                int state = Convert.ToInt32(a["productState"] ?? 0);
                products.Add((S(a, "displayName"), ((state >> 12) & 0xF) == 1, ((state >> 4) & 0xF) == 0));
            }
        }
        catch (ManagementException) { }
        var active = products.Where(p => p.On).ToList();
        if (products.Count > 0) r.System.Add(("Antivirus", string.Join(", ", products.Select(p => p.Name + (p.On ? "" : " (off)")))));
        if (active.Count == 0)
            r.Findings.Add(new Finding("Security", "No antivirus is active", "Real-time protection is off.", 2,
                "Turn Microsoft Defender real-time protection back on, or make sure your antivirus is running.", "windowsdefender://threat", "Open Windows Security"));
        else if (active.Any(p => !p.Current))
            r.Findings.Add(new Finding("Security", $"{active.First(p => !p.Current).Name} definitions are out of date", "", 1, "Update it.", "windowsdefender://threat", "Open Windows Security"));
        else
            r.Findings.Add(new Finding("Security", $"Antivirus active: {string.Join(", ", active.Select(a => a.Name))}", "", 0));
        if (active.Count > 1)
            r.Findings.Add(new Finding("Security", "More than one antivirus is active", string.Join(", ", active.Select(a => a.Name)) + ". Two real-time scanners slow every file access and can conflict.", 1,
                "Keep one; uninstall the others (Defender turns itself off when another is installed)."));

        bool fwOff = new[] { "DomainProfile", "StandardProfile", "PublicProfile" }.Any(p =>
            Reg($@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\{p}", "EnableFirewall") is int v && v == 0);
        if (fwOff)
            r.Findings.Add(new Finding("Security", "Windows Firewall is off for a network profile", "", 1,
                "Turn it back on unless another firewall replaces it.", "windowsdefender://network", "Open Firewall settings"));

        if (Reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled") is int sb)
            r.Findings.Add(sb == 1
                ? new Finding("Security", "Secure Boot is on", "", 0)
                : new Finding("Security", "Secure Boot is off", "Some anti-cheat systems (e.g. Vanguard, newer EA/Battlefield titles) require it.", 1,
                    "Enable it in the BIOS/UEFI setup (needs the disk in GPT/UEFI mode).", Search($"enable Secure Boot {r.System.FirstOrDefault(s => s.Name == "Motherboard").Value}")));
    }

    static void GamingSettings(SanityReport r)
    {
        if (Reg(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AllowAutoGameMode") is int gm && gm == 0)
            r.Findings.Add(new Finding("Gaming", "Game Mode is off", "Game Mode keeps Windows Update and background work from interrupting games.", 1,
                "Settings › Gaming › Game Mode: On.", "ms-settings:gaming-gamemode", "Open Game Mode"));
        else
            r.Findings.Add(new Finding("Gaming", "Game Mode is on", "", 0));

        object? hags = Reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
        if (hags is int h)
            r.Findings.Add(h == 2
                ? new Finding("Gaming", "Hardware-accelerated GPU scheduling is on", "Needed for DLSS Frame Generation.", 0)
                : new Finding("Gaming", "Hardware-accelerated GPU scheduling is off", "Frame generation (DLSS 3/4) needs it; it can also lower latency slightly.", 1,
                    "Settings › Display › Graphics › Change default graphics settings, then restart.", "ms-settings:display-advancedgraphics", "Open Graphics settings"));

        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/getactivescheme") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            string output = p?.StandardOutput.ReadToEnd() ?? "";
            p?.WaitForExit(4000);
            int paren = output.IndexOf('(');
            string plan = paren >= 0 ? output[(paren + 1)..].TrimEnd(')', '\r', '\n', ' ') : output.Trim();
            r.System.Add(("Power plan", plan));
            if (output.Contains("a1841308-3541-4fab-bc81-f71556f20b4a", StringComparison.OrdinalIgnoreCase))
                r.Findings.Add(new Finding("Gaming", "Power saver plan is active", "It caps processor clocks; games run noticeably slower.", 2,
                    "Pick Balanced or High performance (Settings › System › Power).", "ms-settings:powersleep", "Open Power settings"));
        }
        catch { }

        if (SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery
            && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
            r.Findings.Add(new Finding("Gaming", "Running on battery", "Laptops cut CPU and GPU power a lot on battery.", 1, "Plug in the charger for games."));
    }

    static void Bios(SanityReport r)
    {
        foreach (var b in Wmi("SELECT SMBIOSBIOSVersion, Manufacturer, ReleaseDate FROM Win32_BIOS"))
        {
            var date = WmiDate(b, "ReleaseDate");
            string ver = S(b, "SMBIOSBIOSVersion");
            r.System.Add(("BIOS", $"{S(b, "Manufacturer")} {ver}{(date is DateTime d ? $" ({d:yyyy-MM-dd})" : "")}"));
            var pc = PcModel.This;
            var (page, text) = pc.BiosPage.Length > 0 ? (pc.BiosPage, $"BIOS versions for {pc.Full}") : (pc.Support, pc.SupportText);
            if (date is DateTime dd && (DateTime.Now - dd).TotalDays > 3 * 365)
                r.Findings.Add(new Finding("BIOS", $"BIOS is {Age(dd)}", $"Version {ver}. BIOS updates fix memory compatibility, CPU microcode bugs and stability.", 1,
                    "Check the support page of your motherboard/PC for a newer BIOS; read its notes first and never update during a storm or on battery.",
                    page, text));
            else
                r.Findings.Add(new Finding("BIOS", "BIOS is reasonably recent", $"Version {ver}.", 0, "", page, text));
        }
    }

    static void Clutter(SanityReport r)
    {
        int startup = 0;
        foreach (var key in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var run = key.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (run == null) continue;
            using var approved = key.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            foreach (string name in run.GetValueNames())
            {
                // StartupApproved holds a disabled flag (odd first byte) for apps turned off in Task Manager.
                if (approved?.GetValue(name) is byte[] flags && flags.Length > 0 && (flags[0] & 1) == 1) continue;
                startup++;
            }
        }
        try { startup += Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Startup)).Count(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)); } catch { }
        r.Findings.Add(startup > 15
            ? new Finding("Start-up", $"{startup} programs start with Windows", "Each adds boot time, memory use and background CPU while gaming.", 1,
                "Turn off the ones you do not need in Settings › Apps › Startup.", "ms-settings:startupapps", "Open Startup apps")
            : new Finding("Start-up", $"{startup} programs start with Windows", "", 0));

        long temp = 0;
        var sw = Stopwatch.StartNew();
        try
        {
            foreach (var f in new DirectoryInfo(Path.GetTempPath()).EnumerateFiles("*", new System.IO.EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                temp += f.Length;
                if (sw.ElapsedMilliseconds > 8000) break;
            }
        }
        catch { }
        if (temp > 5e9)
            r.Findings.Add(new Finding("Start-up", $"Temp folder holds {temp / 1e9:0.#} GB", "Left-overs from installers and crashed programs.", 1,
                "Storage Sense › Temporary files, or delete the contents of %TEMP% (skip files in use).", "ms-settings:storagesense", "Open Storage settings"));
    }

    static void SensorHealth(SanityReport r, Sensors sensors)
    {
        foreach (var h in sensors.Health.Where(h => h.Group != "This PC")) // the parts are in the summary already
            r.Findings.Add(new Finding("Sensors", $"{h.Group} · {h.Name}", $"{h.Value}{(h.Level > 0 && h.Advice.Length > 0 ? " · " + h.Advice : "")}", h.Level)); // a good value needs no advice
    }
}

/// <summary>Who signed a driver package, asked the way Windows' own pnputil does.</summary>
static class Signature
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Signer
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Catalog;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Version;
        public int Score;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupVerifyInfFile(string inf, nint platform, ref Signer signer);

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool?> Known = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the package behind "oem72.inf" is signed; null when that cannot be told, which is not the same as no. The list of drivers
    /// says "not signed" about packages signed by their maker instead of Microsoft.
    /// </summary>
    public static bool? Of(string inf) => Known.GetOrAdd(inf, name =>
    {
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", name);
            if (!File.Exists(path)) return null;
            var s = new Signer { Size = Marshal.SizeOf<Signer>() };
            return SetupVerifyInfFile(path, 0, ref s) ? true : Meaning(unchecked((uint)Marshal.GetLastWin32Error()), s.Name ?? "");
        }
        catch { return null; }
    });

    internal static bool? Meaning(uint error, string signer) => error switch
    {
        0xE0000241 or 0xE0000242 => true,                          // signed by its maker, whom Windows trusts already or asks about
        0xE000022F or 0xE000023F or 0x800B0100 => false,           // no catalog, or none with a signature
        _ => signer.Length > 0 ? true : null,
    };
}

/// <summary>The sanity check window: run, read, export.</summary>
sealed class SanityForm : Form
{
    readonly Sensors _sensors;
    readonly ListView _list;
    readonly Label _summary;
    readonly TextBox _detail;
    readonly LinkLabel _link;
    readonly Button _run, _export, _copy, _drivers;
    readonly CheckBox _online;
    SanityReport? _report;

    public SanityForm(Sensors sensors)
    {
        _sensors = sensors;
        Dark.Apply(this, "NotchHUD sanity check", new Size(900, 680));
        MinimumSize = new Size(640, 480);

        _summary = new Label
        {
            Dock = DockStyle.Top, Height = 54, Padding = new Padding(14, 12, 0, 0), Font = new Font("Segoe UI Semibold", 11f),
            Text = "Checks drivers, devices, updates, crashes, disks, memory, runtimes, displays and settings. Nothing is changed.",
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(10, 6, 0, 0), BackColor = Dark.Back };
        _run = Dress.Primary(MakeButton("Run check"));
        _export = MakeButton("Export report…");
        _copy = MakeButton("Copy as text");
        _drivers = MakeButton("Drivers for this PC");
        _export.Enabled = _copy.Enabled = _drivers.Enabled = false;
        _online = new CheckBox
        {
            Text = "Ask Windows Update for driver updates (slower, goes online)", Checked = true, AutoSize = true,
            ForeColor = Dark.Dim, Margin = new Padding(14, 8, 0, 0),
        };
        bar.Controls.AddRange(new Control[] { _run, _export, _copy, _drivers, _online });

        _list = new ListView
        {
            Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true, MultiSelect = false,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        _list.Columns.Add("", 60);
        _list.Columns.Add("Area", 120);
        _list.Columns.Add("Finding", 680);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 150, Padding = new Padding(12, 6, 12, 8), BackColor = Dark.Field };
        _detail = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical,
            BackColor = Dark.Field, ForeColor = Dark.Text, Text = "Select a finding to see what it means and how to fix it. Double-click to open its link.",
        };
        _link = new LinkLabel { Dock = DockStyle.Bottom, Height = 24, LinkColor = Dark.Link, ActiveLinkColor = Color.White, Visible = false };
        _link.LinkClicked += (_, _) => Open(_link.Tag as string);
        bottom.Controls.Add(_detail);
        bottom.Controls.Add(_link);

        Controls.Add(_list);
        Controls.Add(bottom);
        Controls.Add(bar);
        Controls.Add(_summary);
        _list.BringToFront();

        _run.Click += (_, _) => RunCheck();
        _export.Click += (_, _) => Export();
        _copy.Click += (_, _) => { if (_report != null) Clipboard.SetText(_report.ToText()); };
        _drivers.Click += (_, _) => { if (_report?.Links.Count > 0) Open(_report.Links[0].Url); };
        _list.SelectedIndexChanged += (_, _) => ShowSelected();
        _list.DoubleClick += (_, _) => { if (Selected() is { Link.Length: > 0 } f) Open(f.Link); };
        Shown += (_, _) => RunCheck();
    }

    static Button MakeButton(string text) => new()
    {
        Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text,
        Padding = new Padding(8, 2, 8, 2), Margin = new Padding(4, 0, 4, 0), FlatAppearance = { BorderColor = Color.FromArgb(70, 70, 78) },
    };

    Finding? Selected() => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as Finding : null;

    void ShowSelected()
    {
        var f = Selected();
        if (f == null) return;
        var sb = new StringBuilder();
        sb.Append(f.Title).Append("\r\n");
        if (f.Detail.Length > 0) sb.Append(f.Detail).Append("\r\n");
        if (f.Fix.Length > 0) sb.Append("\r\nFix: ").Append(f.Fix);
        _detail.Text = sb.ToString();
        _link.Visible = f.Link.Length > 0;
        _link.Text = f.LinkText.Length > 0 ? f.LinkText + "  ↗" : f.Link;
        _link.Tag = f.Link;
    }

    void RunCheck()
    {
        _run.Enabled = _export.Enabled = _copy.Enabled = _online.Enabled = false;
        _list.Items.Clear();
        bool online = _online.Checked;
        Task.Run(() => SanityCheck.Run(_sensors, online, step => Post(() => _summary.Text = $"Checking: {step}…")))
            .ContinueWith(t => Post(() =>
            {
                _run.Enabled = _online.Enabled = true;
                if (t.Exception != null) { _summary.Text = $"The check stopped: {t.Exception.InnerException?.Message.TrimEnd('.')}. Press the button to run it again."; return; }
                _report = t.Result;
                _export.Enabled = _copy.Enabled = true;
                _drivers.Enabled = _report.Links.Count > 0;
                Fill(_report);
            }));
    }

    void Post(Action a)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(a); } catch (ObjectDisposedException) { } catch (InvalidOperationException) { }
    }

    void Fill(SanityReport r)
    {
        _summary.Text = r.Verdict;
        _summary.ForeColor = r.Count(2) > 0 ? Color.FromArgb(255, 107, 127) : r.Count(1) > 0 ? Color.FromArgb(242, 180, 65) : Color.FromArgb(76, 201, 127);
        _list.BeginUpdate();
        foreach (var f in r.Findings.OrderByDescending(f => f.Level))
        {
            var item = new ListViewItem(f.Level == 2 ? "FIX" : f.Level == 1 ? "LOOK" : "OK") { Tag = f, UseItemStyleForSubItems = false };
            item.SubItems.Add(f.Category).ForeColor = Dark.Dim;
            item.SubItems.Add(f.Title);
            item.ForeColor = f.Level == 2 ? Color.FromArgb(255, 107, 127) : f.Level == 1 ? Color.FromArgb(242, 180, 65) : Color.FromArgb(76, 201, 127);
            _list.Items.Add(item);
        }
        foreach (var s in r.Skipped)
        {
            var item = new ListViewItem("—") { Tag = new Finding("Skipped", s, "This check could not run, so it says nothing about your PC. " + (s.Contains("Windows Update") ? "Windows Update did not answer." : "Windows did not give the information it needs."), 0,
                s.Contains("Windows Update") ? "Check the internet connection and that the Windows Update service is not switched off, then check again." : "Run the check again after a restart. If only this one is missing, it can be ignored."), ForeColor = Dark.Dim };
            item.SubItems.Add("Skipped");
            item.SubItems.Add(s);
            _list.Items.Add(item);
        }
        _list.EndUpdate();
    }

    void Export()
    {
        if (_report == null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "Export sanity report",
            Filter = "Web page (*.html)|*.html|Text (*.txt)|*.txt",
            FileName = $"NotchHUD-sanity-{_report.When:yyyyMMdd-HHmm}",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            bool html = dlg.FilterIndex == 1;
            File.WriteAllText(dlg.FileName, html ? _report.ToHtml() : _report.ToText(), new UTF8Encoding(false));
            Open(dlg.FileName);
        }
        catch (Exception ex)
        {
            SettingsForm.FileError(this, "The report could not be saved", ex, "Export sanity report");
        }
    }

    static void Open(string? target)
    {
        if (string.IsNullOrEmpty(target)) return;
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch (Exception ex) { Log.Write("sanity: open failed: " + ex.Message); }
    }
}
