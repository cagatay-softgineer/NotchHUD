using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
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
public sealed record DriverInfo(string Device, string Class, string Provider, string Version, DateTime? Date, bool Signed, string Inf);

public sealed class SanityReport
{
    public DateTime When { get; } = DateTime.Now;
    public List<(string Name, string Value)> System { get; } = new();
    public List<Finding> Findings { get; } = new();
    public List<DriverInfo> Drivers { get; } = new();
    public List<string> Skipped { get; } = new();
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
details summary{cursor:pointer;color:var(--dim);margin:8px 0}footer{margin-top:40px;color:var(--dim);font-size:13px}
</style></head><body><main>
""".Replace("LANGUAGE", L.Code).Replace("TITLE", H("Sanity check")));
        sb.Append($"<h1>{H("Sanity check")}</h1><div class=\"sub\">{H(When.ToString("dddd d MMMM yyyy, HH:mm", L.Dates))} · NotchHUD v{H(Updater.CurrentText)} · {H($"took {Took.TotalSeconds:0} s")}</div>");
        sb.Append($"<div class=\"verdict\">{H(Verdict)}<div class=\"counts\"><span class=\"pill p2\">{H($"{Count(2)} to fix")}</span><span class=\"pill p1\">{H($"{Count(1)} to look at")}</span><span class=\"pill p0\">{H($"{Count(0)} fine")}</span></div></div>");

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
    const string Nvidia = "https://www.nvidia.com/Download/index.aspx";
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

    static string Age(DateTime d)
    {
        var days = (DateTime.Now - d).TotalDays;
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
        foreach (var cs in Wmi("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
        {
            string pc = $"{S(cs, "Manufacturer")} {S(cs, "Model")}";
            if (r.System.All(x => x.Value != pc)) r.System.Add(("Computer", pc));
        }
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
        [43] = ("Windows stopped it after it reported problems", "Reconnect it on another port, update the driver; for a GPU check power cables."),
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
            int level = code is 22 or 14 or 21 ? 1 : 2;
            r.Findings.Add(new Finding("Devices", $"{name}: {meaning}", $"Device Manager code {code} · {id}", level, fix,
                code == 22 ? DeviceErrors : Search($"{id} driver"), code == 22 ? "What device error codes mean" : "Search for this device's driver"));
            bad++;
        }
        if (bad == 0) r.Findings.Add(new Finding("Devices", "Every device has a working driver", "No device in Device Manager reports a problem.", 0));
    }

    static void Drivers(SanityReport r)
    {
        foreach (var d in Wmi("SELECT DeviceName, DeviceClass, DriverProviderName, DriverVersion, DriverDate, IsSigned, InfName FROM Win32_PnPSignedDriver"))
        {
            string name = S(d, "DeviceName");
            if (name.Length == 0) continue;
            bool signed = d["IsSigned"] is not bool b || b;
            r.Drivers.Add(new DriverInfo(name, S(d, "DeviceClass"), S(d, "DriverProviderName"), S(d, "DriverVersion"), WmiDate(d, "DriverDate"), signed, S(d, "InfName")));
        }

        // Unsigned drivers are rare on modern Windows and a common cause of blue screens.
        foreach (var d in r.Drivers.Where(d => !d.Signed).GroupBy(d => d.Inf + d.Version).Select(g => g.First()))
            r.Findings.Add(new Finding("Drivers", $"Unsigned driver: {d.Device}", $"{d.Provider} {d.Version} ({d.Inf})", 2,
                "Replace it with a signed driver from the maker, or remove the program that installed it.", Search($"{d.Device} driver download")));

        // Third-party drivers for the parts that matter most, years old.
        var important = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "NET", "MEDIA", "SCSIADAPTER", "HDC", "BLUETOOTH", "SYSTEM", "USB" };
        var old = r.Drivers
            .Where(d => important.Contains(d.Class) && d.Date is DateTime dt && (DateTime.Now - dt).TotalDays > 3 * 365
                        && !d.Provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) && d.Provider.Length > 0)
            .GroupBy(d => d.Provider + "|" + d.Version)
            .Select(g => g.First())
            .ToList();
        foreach (var d in old.Take(12))
            r.Findings.Add(new Finding("Drivers", $"Old {ClassName(d.Class)} driver: {d.Device}", $"{d.Provider} {d.Version}, {Age(d.Date!.Value)}", 1,
                "Check the support page of your PC or motherboard (or the chip maker) for a newer version. Old chipset, network and audio drivers cause stutter and dropouts.",
                Search($"{d.Device} {d.Provider} latest driver")));
        if (old.Count > 12)
            r.Findings.Add(new Finding("Drivers", $"{old.Count - 12} more drivers over 3 years old", "See the driver list at the end of the report.", 1));

        int third = r.Drivers.Count(d => !d.Provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase));
        r.System.Add(("Drivers", $"{r.Drivers.Count} installed, {third} from other makers than Microsoft"));
        if (old.Count == 0 && !r.Drivers.Any(d => !d.Signed))
            r.Findings.Add(new Finding("Drivers", "Drivers are signed and reasonably current", $"{r.Drivers.Count} drivers checked.", 0));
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
                "nvidia" => (Nvidia, "NVIDIA driver downloads"),
                "amd" => (Amd, "AMD driver downloads"),
                "intel" => (Intel, "Intel Driver & Support Assistant"),
                _ => (Search($"{name} driver"), "Search for this card's driver"),
            };
            var date = WmiDate(g, "DriverDate");
            string ver = S(g, "DriverVersion");
            string detail = $"Driver {ver}{(date is DateTime dd ? $", {dd:yyyy-MM-dd} ({Age(dd)})" : "")}.";
            double days = date is DateTime d2 ? (DateTime.Now - d2).TotalDays : 0;
            var part = Hardware.Gpu(name, float.NaN);
            bool legacy = part.Known is { LegacyDriver: true };
            bool laptopIgpu = Hardware.IsIntegrated(name);
            if (legacy && days <= 730)
                r.Findings.Add(new Finding("Graphics", $"{name}: driver is fine for this card", detail +
                    $" {part.Known!.Family} cards only get occasional fixes now, no tuning for new games, so an older date is normal.", 0, "", link, site));
            else if (days > (laptopIgpu ? 730 : 270))
                r.Findings.Add(new Finding("Graphics", $"{name}: driver is {Age(date!.Value)}", detail +
                    " New games are tuned for recent drivers, and old ones miss bug and crash fixes.", 1,
                    "Download the newest driver from the maker; for a laptop, the PC maker's page may carry the tested one.", link, site));
            else
                r.Findings.Add(new Finding("Graphics", $"{name}: driver is current", detail, 0, "", link, site));
        }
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
        var found = new List<(string Title, bool Driver)>();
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
                    found.Add(((string)u.Title, (int)u.Type == 2));
                }
            }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        if (!t.Join(TimeSpan.FromSeconds(120))) throw new TimeoutException("Windows Update did not answer within 2 minutes");
        if (error != null) throw error;

        var drivers = found.Where(f => f.Driver).ToList();
        // Defender signature updates install themselves several times a day; not worth a line.
        var other = found.Where(f => !f.Driver && !f.Title.Contains("Security Intelligence Update", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var d in drivers.Take(15))
            r.Findings.Add(new Finding("Driver updates", $"Driver update available: {d.Title}", "Offered by Windows Update.", 1,
                "Settings › Windows Update › Advanced options › Optional updates › Driver updates. Prefer the maker's own driver for graphics cards.",
                "ms-settings:windowsupdate-optionalupdates", "Open optional updates"));
        if (other.Count > 0)
            r.Findings.Add(new Finding("Windows", $"{other.Count} Windows update{(other.Count == 1 ? "" : "s")} not installed yet",
                string.Join(" · ", other.Take(5).Select(o => o.Title)) + (other.Count > 5 ? " …" : ""), 1,
                "Install them from Windows Update.", "ms-settings:windowsupdate", "Open Windows Update"));
        if (found.Count == 0)
            r.Findings.Add(new Finding("Driver updates", "Windows Update has nothing waiting", "No pending Windows or driver updates.", 0));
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

    static void Disks(SanityReport r)
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            double freePct = 100.0 * d.AvailableFreeSpace / d.TotalSize;
            string detail = $"{d.AvailableFreeSpace / 1e9:0} GB free of {d.TotalSize / 1e9:0} GB ({freePct:0}%).";
            bool system = d.Name.StartsWith(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:", StringComparison.OrdinalIgnoreCase);
            if (freePct < 10 || (system && d.AvailableFreeSpace < 20e9))
                r.Findings.Add(new Finding("Disks", $"Drive {d.Name} is almost full", detail + (system ? " Windows needs room for updates, the page file and shader caches." : " Games patch badly and SSDs slow down when full."), 2,
                    "Free space with Storage Sense / Disk Cleanup (incl. system files), uninstall unused games, clear old shader caches.", "ms-settings:storagesense", "Open Storage settings"));
            else if (freePct < 20)
                r.Findings.Add(new Finding("Disks", $"Drive {d.Name} is getting full", detail, 1, "Keep at least 15–20% free on SSDs.", "ms-settings:storagesense", "Open Storage settings"));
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
            string board = r.System.FirstOrDefault(s => s.Name == "Motherboard").Value ?? "";
            string computer = r.System.FirstOrDefault(s => s.Name == "Computer").Value ?? board;
            string model = board.Length > 0 && !board.Contains("To be filled", StringComparison.OrdinalIgnoreCase) ? board : computer;
            if (date is DateTime dd && (DateTime.Now - dd).TotalDays > 3 * 365)
                r.Findings.Add(new Finding("BIOS", $"BIOS is {Age(dd)}", $"Version {ver}. BIOS updates fix memory compatibility, CPU microcode bugs and stability.", 1,
                    "Check the support page of your motherboard/PC for a newer BIOS; read its notes first and never update during a storm or on battery.",
                    Search($"{model} BIOS download"), "Find the BIOS for this board"));
            else
                r.Findings.Add(new Finding("BIOS", "BIOS is reasonably recent", $"Version {ver}.", 0, "", Search($"{model} BIOS download"), "Check for a newer BIOS"));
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
            r.Findings.Add(new Finding("Sensors", $"{h.Group} · {h.Name}", $"{h.Value}{(h.Advice.Length > 0 ? " · " + h.Advice : "")}", h.Level));
    }
}

/// <summary>The sanity check window: run, read, export.</summary>
sealed class SanityForm : Form
{
    readonly Sensors _sensors;
    readonly ListView _list;
    readonly Label _summary;
    readonly TextBox _detail;
    readonly LinkLabel _link;
    readonly Button _run, _export, _copy;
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
        _run = MakeButton("Run check");
        _export = MakeButton("Export report…");
        _copy = MakeButton("Copy as text");
        _export.Enabled = _copy.Enabled = false;
        _online = new CheckBox
        {
            Text = "Ask Windows Update for driver updates (slower, goes online)", Checked = true, AutoSize = true,
            ForeColor = Dark.Dim, Margin = new Padding(14, 8, 0, 0),
        };
        bar.Controls.AddRange(new Control[] { _run, _export, _copy, _online });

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
        _link = new LinkLabel { Dock = DockStyle.Bottom, Height = 24, LinkColor = Color.FromArgb(122, 167, 255), ActiveLinkColor = Color.White, Visible = false };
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
