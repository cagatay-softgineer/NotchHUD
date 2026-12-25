using System.Management;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NotchHUD;

/// <summary>One line of hardware.json: how to recognise a part and what is known about it.</summary>
sealed class HardwareEntry
{
    public string Match { get; set; } = "";
    public string Family { get; set; } = "";
    public int Year { get; set; }
    public float Limit { get; set; }          // maker's maximum temperature, 0 when not published
    public bool Current { get; set; }         // newest generation on sale
    public bool LegacyDriver { get; set; }    // the maker only ships occasional fixes for it now

    Regex? _regex;
    public bool Fits(string name)
    {
        try
        {
            _regex ??= new Regex(Match, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
            return _regex.IsMatch(name);
        }
        catch { return false; }
    }
}

/// <summary>The processor and graphics card list, shipped in the exe and refreshed from GitHub.</summary>
sealed class HardwareList
{
    public string Updated { get; set; } = "";
    public List<HardwareEntry> Cpu { get; set; } = new();
    public List<HardwareEntry> Gpu { get; set; } = new();

    static string FilePath => Path.Combine(Log.Folder, "hardware.json");
    static HardwareList? _current;

    public static HardwareList Current => _current ??= Load();

    static HardwareList Load()
    {
        HardwareList shipped = new();
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("hardware.json");
            if (s != null) shipped = Parse(new StreamReader(s).ReadToEnd()) ?? shipped;
        }
        catch (Exception ex) { Log.Write("hardware list: " + ex.Message); }
        try
        {
            if (File.Exists(FilePath) && Parse(File.ReadAllText(FilePath)) is { } saved && saved.IsNewerThan(shipped)) return saved;
        }
        catch (Exception ex) { Log.Write("saved hardware list: " + ex.Message); }
        return shipped;
    }

    bool IsNewerThan(HardwareList other) => string.CompareOrdinal(Updated, other.Updated) > 0;

    /// <summary>
    /// Null unless the text is a complete list with sane values. A limit outside
    /// 60 to 115 degrees is dropped, so a bad entry cannot switch heat warnings off.
    /// </summary>
    internal static HardwareList? Parse(string json)
    {
        if (json.Length > 512 * 1024) return null;
        HardwareList? list;
        try { list = JsonSerializer.Deserialize<HardwareList>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (JsonException) { return null; }
        if (list?.Cpu == null || list.Gpu == null || list.Cpu.Count == 0 || list.Gpu.Count == 0
            || !Regex.IsMatch(list.Updated ?? "", @"^\d{4}-\d\d-\d\d$")) return null;
        foreach (var e in list.Cpu.Concat(list.Gpu))
            if (e.Limit is < 60 or > 115) e.Limit = 0;
        return list;
    }

    /// <summary>Takes over a downloaded list when it is valid and newer. True when it was.</summary>
    public static bool Accept(string json)
    {
        if (Parse(json) is not { } list || !list.IsNewerThan(Current)) return false;
        _current = list;
        SafeFile.Write(FilePath, json);
        return true;
    }
}

/// <summary>A recognised part: what it is, how old, and the temperature it must stay under.</summary>
sealed record Part(string Name, HardwareEntry? Known, float Limit, string LimitSource)
{
    /// <summary>"Zen 5 (Granite Ridge) · 2024 · current generation · limit 95°".</summary>
    public string Describe()
    {
        var bits = new List<string>();
        if (Known != null)
        {
            bits.Add(Known.Family);
            if (Known.Year > 0) bits.Add(Known.Year.ToString());
            if (Known.Current) bits.Add("current generation");
        }
        else bits.Add("not in the hardware list yet");
        if (Limit > 0) bits.Add($"limit {Limit:0}° ({LimitSource})");
        return string.Join(" · ", bits);
    }
}

/// <summary>Recognises the parts of this PC and notices when one was replaced.</summary>
static class Hardware
{
    /// <summary>
    /// Graphics built into a processor. New ones no longer say "Graphics" the same
    /// way: Radeon 890M and 8060S, Arc 140V, Arc B390 (Panther Lake).
    /// </summary>
    static readonly Regex IntegratedGpu = new(
        @"Radeon(\(TM\)|™)?( Pro)?( RX Vega| Vega| R\d)?( \d+)? Graphics|Radeon(\(TM\)|™)? \d{3}M\b|Radeon(\(TM\)|™)? 8\d{3}S\b" +
        @"|UHD|Iris|HD Graphics|Intel(\(R\)|®)? Graphics" +
        @"|Arc(\(TM\)|™)?( Pro)? (Graphics|\d{2,3}[TV]\b|B3[79]0\b)|Adreno", RegexOptions.IgnoreCase);

    public static bool IsIntegrated(string gpuName) => IntegratedGpu.IsMatch(gpuName);

    /// <param name="reported">Limit read from the processor itself, or NaN.</param>
    public static Part Cpu(string name, float reported) => Identify(name, HardwareList.Current.Cpu, reported, "from the processor");

    /// <param name="reported">Limit reported by the graphics driver, or NaN.</param>
    public static Part Gpu(string name, float reported) =>
        Identify(name, IsIntegrated(name) ? new List<HardwareEntry>() : HardwareList.Current.Gpu, reported, "from the driver");

    static Part Identify(string name, List<HardwareEntry> list, float reported, string source)
    {
        var known = list.FirstOrDefault(e => e.Fits(name));
        if (reported is >= 70 and <= 115) return new Part(name, known, reported, source);
        return known is { Limit: > 0 } ? new Part(name, known, known.Limit, "maker's specification") : new Part(name, known, 0, "");
    }

    /// <summary>Windows build with its update number, such as 26300.1234.</summary>
    public static readonly string WindowsBuild = ReadBuild();

    static string ReadBuild()
    {
        try { return $"{Environment.OSVersion.Version.Build}.{Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 0)}"; }
        catch { return Environment.OSVersion.Version.Build.ToString(); }
    }

    static (string gpu, string version, long at) _driver;

    /// <summary>Version of the driver of a graphics card, or "". Looked up again after ten minutes: a new one needs no restart.</summary>
    public static string DriverOf(string gpu)
    {
        if (gpu.Length == 0) return "";
        if (_driver.gpu == gpu && Environment.TickCount64 - _driver.at < 600_000) return _driver.version;
        string version = "";
        try
        {
            using var cards = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            foreach (string sub in cards?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (!sub.All(char.IsDigit)) continue;
                using var card = cards!.OpenSubKey(sub);
                if (card?.GetValue("DriverDesc") is string name && string.Equals(name, gpu, StringComparison.OrdinalIgnoreCase))
                    version = card.GetValue("DriverVersion") as string ?? "";
            }
        }
        catch { }
        _driver = (gpu, version, Environment.TickCount64);
        return version;
    }

    /// <summary>Motherboard, BIOS and memory, for the health window. Slow; call from a worker thread.</summary>
    public static List<HealthItem> Board()
    {
        var list = new List<HealthItem>();
        void Query(string wql, Action<ManagementObject> each)
        {
            try
            {
                using var s = new ManagementObjectSearcher(@"root\cimv2", wql) { Options = { Timeout = TimeSpan.FromSeconds(15) } };
                foreach (ManagementObject o in s.Get()) using (o) each(o);
            }
            catch (Exception ex) { Log.Write("hardware query failed: " + ex.Message); }
        }
        static string S(ManagementObject o, string p) => o[p]?.ToString()?.Trim() ?? "";

        string board = "", bios = "", type = "", speed = "";
        double gb = 0;
        int sticks = 0;
        Query("SELECT Manufacturer, Product FROM Win32_BaseBoard", o => board = $"{S(o, "Manufacturer")} {S(o, "Product")}".Trim());
        Query("SELECT SMBIOSBIOSVersion FROM Win32_BIOS", o => bios = S(o, "SMBIOSBIOSVersion"));
        Query("SELECT Capacity, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory", o =>
        {
            sticks++;
            if (double.TryParse(S(o, "Capacity"), out double bytes)) gb += bytes / 1073741824.0;
            type = S(o, "SMBIOSMemoryType") switch
            {
                "20" => "DDR", "21" => "DDR2", "24" => "DDR3", "26" => "DDR4", "29" => "LPDDR3", "30" => "LPDDR4", "34" => "DDR5", "35" => "LPDDR5",
                _ => "",
            };
            speed = S(o, "ConfiguredClockSpeed");
        });
        if (board.Length > 0) list.Add(new HealthItem("hw-board", "This PC", "Motherboard", board + (bios.Length > 0 ? $" · BIOS {bios}" : ""), 0, ""));
        if (gb > 0)
            list.Add(new HealthItem("hw-memory", "This PC", "Memory",
                $"{gb:0} GB{(type.Length > 0 ? " " + type : "")}{(speed is "" or "0" ? "" : (type.Length > 0 ? "-" : " at ") + speed)} · {sticks} module{(sticks == 1 ? "" : "s")}", 0, ""));
        return list;
    }

    /// <summary>
    /// Compares the processor and graphics card with the ones seen last time.
    /// Returns what is new, or null. After a change, earlier sessions are marked
    /// with the old parts, so "your usual FPS" starts afresh on the new ones.
    /// </summary>
    public static string? NoticeChange(Config c, string cpu, string gpu)
    {
        // A laptop's graphics card can be asleep at start-up, leaving only the integrated one; that is no change.
        if (IsIntegrated(gpu) && c.LastGpu.Length > 0 && !IsIntegrated(c.LastGpu)) gpu = "";
        string? changed = null;
        if (c.LastCpu.Length > 0 && cpu.Length > 0 && c.LastCpu != cpu) changed = cpu;
        if (c.LastGpu.Length > 0 && gpu.Length > 0 && c.LastGpu != gpu) changed = changed == null ? gpu : $"{changed} and {gpu}";
        if (changed != null) History.StampHardware(c.LastCpu, c.LastGpu);
        if ((cpu.Length > 0 && c.LastCpu != cpu) || (gpu.Length > 0 && c.LastGpu != gpu))
        {
            if (cpu.Length > 0) c.LastCpu = cpu;
            if (gpu.Length > 0) c.LastGpu = gpu;
            c.Save();
        }
        return changed;
    }
}
