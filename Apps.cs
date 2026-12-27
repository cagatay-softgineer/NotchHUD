using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NotchHUD;

/// <summary>Something NotchHUD noticed while an app was in front, with where to change it.</summary>
sealed record AppFinding(string Id, string Chip, string Text, string Tip);

/// <summary>One time an app was used, as kept in apps.json. Only the seconds it was in front count.</summary>
sealed class AppRecord
{
    public string Name { get; set; } = "";
    public string Key { get; set; } = "";     // its process name
    public string Kind { get; set; } = "";
    public DateTime Start { get; set; }
    public int Seconds { get; set; }
    public float Gpu { get; set; }            // averages: percent of the graphics card, its encoder and decoder, and of the whole processor
    public float Enc { get; set; }
    public float Dec { get; set; }
    public float Cpu { get; set; }
    public float Fps { get; set; }            // while it drew, 0 when it did not
    public float VramPeakMB { get; set; }     // the app's own video memory
    public float RamPeakMB { get; set; }
    public Dictionary<string, int> Found { get; set; } = new(); // finding -> seconds
}

/// <summary>What apps did, kept apart from the games' history: it never counts towards a game, a lesson or a shared result.</summary>
static class AppHistory
{
    static string FilePath => Path.Combine(Log.Folder, "apps.json");
    static List<AppRecord>? _all;
    static readonly object Gate = new();
    const int Most = 400;

    public static List<AppRecord> Snapshot()
    {
        lock (Gate) return new(_all ??= SafeFile.Read<List<AppRecord>>(FilePath) ?? new());
    }

    public static void Add(AppRecord r)
    {
        lock (Gate)
        {
            _all ??= SafeFile.Read<List<AppRecord>>(FilePath) ?? new();
            _all.Add(r);
            if (_all.Count > Most) _all.RemoveRange(0, _all.Count - Most);
            if (Config.ReadOnly) return;
            try { SafeFile.Write(FilePath, JsonSerializer.Serialize(_all)); }
            catch (Exception ex) { Log.Write("saving app sessions: " + ex.Message); }
        }
    }

    /// <summary>For tests and previews: a list of its own instead of the file.</summary>
    internal static void Use(List<AppRecord> records) { lock (Gate) _all = records; }
}

/// <summary>
/// Readings of one running app, all its processes together (a browser draws in one process and shows in another):
/// how much of the graphics card, its video encoder and decoder, the processor and the memory it takes.
/// Sampled on a worker thread, once a second while the app is in front.
/// </summary>
sealed class AppWatch : IDisposable
{
    public readonly AppInfo App;
    public readonly string Process;
    public readonly DateTime Start = DateTime.Now;

    public volatile float Gpu = float.NaN, Enc = float.NaN, Dec = float.NaN, Cpu = float.NaN, VramMB = float.NaN, RamMB = float.NaN;

    /// <summary>The encoder OBS Studio is set to, read when the session starts. Null for other apps or when unknown.</summary>
    public ObsEncoder? Obs;

    // Session totals, from the UI thread.
    public int Seconds;
    double _gpu, _enc, _dec, _cpu, _fps;
    int _gpuN, _cpuN, _fpsN;
    float _vramPeak, _ramPeak;
    readonly Dictionary<string, int> _found = new(), _run = new();

    readonly Dictionary<string, PerformanceCounter> _engines = new(), _memory = new();
    Dictionary<int, TimeSpan> _cpuWas = new();
    long _cpuAt, _scanAt = long.MinValue / 2;
    int _busy;
    bool _gone, _noCounters;

    public AppWatch(AppInfo app, string process) => (App, Process) = (app, process);

    public void Kick()
    {
        if (_gone || Interlocked.Exchange(ref _busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { Sample(); }
            catch (Exception ex) { Log.Write("app readings: " + ex.Message); }
            finally { Volatile.Write(ref _busy, 0); }
        });
    }

    void Sample()
    {
        var procs = System.Diagnostics.Process.GetProcessesByName(Process);
        var pids = new HashSet<int>();
        try
        {
            long now = Environment.TickCount64;
            var cpu = new Dictionary<int, TimeSpan>();
            double used = 0, ram = 0;
            foreach (var p in procs)
            {
                try
                {
                    pids.Add(p.Id);
                    var t = p.TotalProcessorTime;
                    cpu[p.Id] = t;
                    if (_cpuWas.TryGetValue(p.Id, out var was)) used += (t - was).TotalMilliseconds;
                    ram += p.WorkingSet64 / 1048576.0;
                }
                catch { } // gone, or not ours to read
            }
            if (_cpuAt > 0 && now > _cpuAt) Cpu = (float)Math.Clamp(used / ((now - _cpuAt) * Environment.ProcessorCount) * 100, 0, 100);
            (_cpuWas, _cpuAt) = (cpu, now);
            RamMB = (float)ram;
        }
        finally { foreach (var p in procs) p.Dispose(); }
        if (_noCounters) return;

        try
        {
            // Listing the counters is slow: once in ten seconds, and only those of this app.
            long at = Environment.TickCount64;
            if (at - _scanAt > 10_000)
            {
                _scanAt = at;
                Keep(_engines, "GPU Engine", "Utilization Percentage", pids);
                Keep(_memory, "GPU Process Memory", "Dedicated Usage", pids);
            }
            float d3 = 0, enc = 0, dec = 0;
            var byType = new Dictionary<string, float>();
            foreach (var (name, c) in _engines.ToList())
            {
                float v;
                try { v = c.NextValue(); } catch { c.Dispose(); _engines.Remove(name); continue; }
                int t = name.IndexOf("engtype_", StringComparison.Ordinal);
                string type = t >= 0 ? name[(t + 8)..] : "";
                byType[type] = byType.GetValueOrDefault(type) + v;
            }
            foreach (var (type, v) in byType)
            {
                if (type.StartsWith("VideoEncode", StringComparison.OrdinalIgnoreCase)) enc = Math.Max(enc, v);
                else if (type.StartsWith("VideoDecode", StringComparison.OrdinalIgnoreCase)) dec = Math.Max(dec, v);
                else if (!type.StartsWith("Copy", StringComparison.OrdinalIgnoreCase) && !type.StartsWith("Security", StringComparison.OrdinalIgnoreCase)) d3 = Math.Max(d3, v);
            }
            (Gpu, Enc, Dec) = (Math.Min(100, d3), Math.Min(100, enc), Math.Min(100, dec));
            double bytes = 0;
            foreach (var (name, c) in _memory.ToList())
                try { bytes += c.NextValue(); } catch { c.Dispose(); _memory.Remove(name); }
            VramMB = _memory.Count == 0 ? float.NaN : (float)(bytes / 1048576.0);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _noCounters = true;
            Log.Write("GPU counters for apps unavailable: " + ex.Message);
        }
    }

    /// <summary>Counters for the instances of these processes ("pid_1234_luid_…"), new ones added, gone ones dropped.</summary>
    static void Keep(Dictionary<string, PerformanceCounter> have, string category, string counter, HashSet<int> pids)
    {
        var names = new PerformanceCounterCategory(category).GetInstanceNames().Where(n => n.StartsWith("pid_") && n.IndexOf('_', 4) is > 4 and var e && int.TryParse(n[4..e], out int pid) && pids.Contains(pid)).ToHashSet();
        foreach (string gone in have.Keys.Where(k => !names.Contains(k)).ToList()) { have[gone].Dispose(); have.Remove(gone); }
        foreach (string n in names) if (!have.ContainsKey(n)) have[n] = new PerformanceCounter(category, counter, n, true);
    }

    static readonly HashSet<string> Renders = new() { "3d", "video", "photo", "engine", "cad", "ai", "encode" };
    static readonly HashSet<string> Encodes = new() { "stream", "call", "encode" };
    static readonly HashSet<string> Plays = new() { "browser", "player" };

    /// <summary>One second in front: counts towards the session, and towards what it found.</summary>
    public void Second(float fps, Sensors m)
    {
        Seconds++;
        float gpu = Gpu, cpu = Cpu, enc = Enc, dec = Dec;
        if (!float.IsNaN(gpu)) { _gpu += gpu; _enc += float.IsNaN(enc) ? 0 : enc; _dec += float.IsNaN(dec) ? 0 : dec; _gpuN++; }
        if (!float.IsNaN(cpu)) { _cpu += cpu; _cpuN++; }
        if (fps > 0) { _fps += fps; _fpsN++; }
        if (!float.IsNaN(VramMB)) _vramPeak = Math.Max(_vramPeak, VramMB);
        if (!float.IsNaN(RamMB)) _ramPeak = Math.Max(_ramPeak, RamMB);

        bool counted = !float.IsNaN(gpu) && !float.IsNaN(cpu);
        string k = App.Kind;
        Count("cpu", counted && Renders.Contains(k) && cpu >= 60 && gpu < 15);
        Count("encode", counted && Encodes.Contains(k) && cpu >= 40 && enc < 1);
        Count("accel", counted && Plays.Contains(k) && fps >= 20 && cpu >= 25 && gpu < 3 && dec < 1);
        Count("vram", App.Show.Contains("vram") && m.VramPct >= 95);
        Count("ram", m.RamPct >= 92);
        Count("hot", m.CpuThrottle.Length > 0 || m.GpuThrottle.Length > 0);
    }

    void Count(string id, bool now)
    {
        _run[id] = now ? _run.GetValueOrDefault(id) + 1 : 0;
        if (now) _found[id] = _found.GetValueOrDefault(id) + 1;
    }

    /// <summary>What has held for the last ten seconds, for the notch.</summary>
    public string NowFound => _run.Where(r => r.Value >= 10).Select(r => r.Key).FirstOrDefault() ?? (Obs is { Hardware: false } ? "obs" : "");

    public AppRecord Record() => new()
    {
        Name = App.Name, Key = Process, Kind = App.Kind, Start = Start, Seconds = Seconds,
        Gpu = _gpuN > 0 ? (float)(_gpu / _gpuN) : 0, Enc = _gpuN > 0 ? (float)(_enc / _gpuN) : 0, Dec = _gpuN > 0 ? (float)(_dec / _gpuN) : 0,
        Cpu = _cpuN > 0 ? (float)(_cpu / _cpuN) : 0, Fps = _fpsN >= 10 ? (float)(_fps / _fpsN) : 0, VramPeakMB = _vramPeak, RamPeakMB = _ramPeak,
        Found = Apps.Lasting(_found).ToDictionary(f => f.Key, f => f.Value),
    };

    public void Dispose()
    {
        _gone = true;
        if (Interlocked.Exchange(ref _busy, 1) == 1) return; // a sample is running; leave the counters to the garbage collector
        foreach (var c in _engines.Values.Concat(_memory.Values)) c.Dispose();
        _engines.Clear();
        _memory.Clear();
    }
}

/// <summary>The encoder of OBS Studio's profile in use.</summary>
sealed record ObsEncoder(string Id, string Name, bool? Hardware, string File);

static class Apps
{
    /// <summary>Seconds each finding needs before it counts for a session.</summary>
    static int Needs(string id) => id is "vram" or "ram" or "hot" ? 30 : 60;

    internal static IEnumerable<KeyValuePair<string, int>> Lasting(Dictionary<string, int> found) => found.Where(f => f.Value >= Needs(f.Key));

    public static string KindName(string kind) => kind switch
    {
        "3d" => "3D", "video" => "Video editing", "stream" => "Streaming and recording", "encode" => "Video converter", "photo" => "Photo and drawing",
        "engine" => "Game engine", "cad" => "CAD", "ai" => "AI", "browser" => "Browser", "player" => "Video player", "call" => "Calls and chat", _ => "App",
    };

    /// <summary>The short word on the notch.</summary>
    public static string KindChip(string kind) => kind switch
    {
        "3d" => "3D", "video" => "VIDEO", "stream" => "STREAM", "encode" => "CONVERT", "photo" => "PHOTO", "engine" => "ENGINE",
        "cad" => "CAD", "ai" => "AI", "browser" => "BROWSER", "player" => "PLAYER", "call" => "CALL", _ => "APP",
    };

    static string Time(int sec) => sec >= 120 ? $"{sec / 60} min" : $"{sec} s";

    /// <summary>What a finding means, how long it held and where to change it.</summary>
    public static AppFinding Explain(string id, int seconds, AppInfo? app, ObsEncoder? obs = null)
    {
        string tip = app?.Tips.FirstOrDefault() ?? "";
        string name = app?.Name ?? "The app";
        return id switch
        {
            "cpu" => new(id, "ON THE PROCESSOR", $"The processor did the work for {Time(seconds)} while the graphics card waited",
                tip.Length > 0 ? tip : "Look in the app's preferences for GPU rendering or hardware acceleration"),
            "encode" => new(id, "PROCESSOR ENCODING", $"Video was encoded on the processor for {Time(seconds)}",
                tip.Length > 0 ? tip : "Look in its settings for a hardware encoder: NVENC on GeForce, AMF on Radeon, QuickSync on Intel"),
            "accel" => new(id, "NO GPU DECODING", $"Video played without the graphics card for {Time(seconds)}",
                tip.Length > 0 ? tip : "Look in its settings for hardware acceleration"),
            "vram" => new(id, "VRAM FULL", $"Video memory was full for {Time(seconds)}",
                "Close other programs that use the graphics card, or work with a smaller preview or smaller textures"),
            "ram" => new(id, "MEMORY FULL", $"For {Time(seconds)} memory was nearly full", "Close programs you do not need while you work"),
            "hot" => new(id, "THROTTLING", $"The processor or the graphics card slowed down from heat or power for {Time(seconds)}",
                "Problems and fixes in the tray menu says which one, and what helps"),
            "obs" => new(id, "PROCESSOR ENCODING", $"{name} encodes with {obs?.Name ?? "x264"} on the processor", tip),
            _ => new(id, "", id, ""),
        };
    }

    /// <summary>Everything found in these sessions, the longest first, and the encoder setting of OBS Studio.</summary>
    public static List<AppFinding> Findings(AppInfo app, IEnumerable<AppRecord> records, ObsEncoder? obs)
    {
        var sum = new Dictionary<string, int>();
        foreach (var r in records) foreach (var (id, s) in r.Found) sum[id] = sum.GetValueOrDefault(id) + s;
        var list = sum.OrderByDescending(s => s.Value).Select(s => Explain(s.Key, s.Value, app)).ToList();
        if (obs is { Hardware: false }) list.Insert(0, Explain("obs", 0, app, obs));
        return list;
    }

    // ------------------------------------------------------------ OBS Studio

    static readonly Regex Software = new("x264|x265|aom|svt|rav1e|openh264", RegexOptions.IgnoreCase);
    static readonly Regex HardwareEnc = new("nvenc|amf|amd|qsv|quicksync|vce|mf_", RegexOptions.IgnoreCase);

    /// <summary>The encoder of the profile OBS Studio uses, or null when there is none to read.</summary>
    public static ObsEncoder? Obs(string? folder = null)
    {
        try
        {
            folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio");
            string profile = "";
            foreach (string f in new[] { "user.ini", "global.ini" })
                if (profile.Length == 0 && File.Exists(Path.Combine(folder, f))) profile = Ini(File.ReadAllText(Path.Combine(folder, f)), "Basic", "ProfileDir");
            if (profile.Length == 0 || profile.Contains("..") || profile.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return null;
            string file = Path.Combine(folder, "basic", "profiles", profile, "basic.ini");
            if (!File.Exists(file)) return null;
            return Encoder(File.ReadAllText(file), file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static ObsEncoder? Encoder(string ini, string file)
    {
        bool advanced = Ini(ini, "Output", "Mode").Equals("Advanced", StringComparison.OrdinalIgnoreCase);
        string id = advanced ? Ini(ini, "AdvOut", "Encoder") : Ini(ini, "SimpleOutput", "StreamEncoder");
        if (id.Length == 0) return null;
        bool? hardware = Software.IsMatch(id) ? false : HardwareEnc.IsMatch(id) ? true : null;
        string l = id.ToLowerInvariant();
        string name = l.Contains("x264") ? "x264" : l.Contains("x265") ? "x265" : l.Contains("nvenc") ? "NVIDIA NVENC" : l.Contains("qsv") ? "QuickSync"
            : l.Contains("amf") || l is "amd" or "amd_hevc" or "amd_av1" ? "AMD" : l.Contains("svt") || l.Contains("aom") ? "AV1 (software)" : id;
        return new ObsEncoder(id, name, hardware, file);
    }

    /// <summary>A value of an ini file, "" when it is not there.</summary>
    internal static string Ini(string text, string section, string key)
    {
        string at = "";
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith('[') && line.EndsWith(']')) { at = line[1..^1]; continue; }
            int eq = line.IndexOf('=');
            if (eq > 0 && at.Equals(section, StringComparison.OrdinalIgnoreCase) && line[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return line[(eq + 1)..].Trim();
        }
        return "";
    }

    // ------------------------------------------------------------ on this PC

    static List<string>? _installed;
    static long _installedAt;

    /// <summary>Names in Windows' list of installed programs. Reads the registry: call from a worker thread.</summary>
    static List<string> InstalledNames()
    {
        if (_installed != null && Environment.TickCount64 - _installedAt < 600_000) return _installed;
        var names = new List<string>();
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            foreach (string path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                try
                {
                    using var key = hive.OpenSubKey(path);
                    if (key == null) continue;
                    foreach (string sub in key.GetSubKeyNames())
                        try { using var k = key.OpenSubKey(sub); if (k?.GetValue("DisplayName") is string n && n.Length > 0) names.Add(n); } catch { }
                }
                catch { }
        _installedAt = Environment.TickCount64;
        return _installed = names;
    }

    internal static bool Listed(AppInfo app, IEnumerable<string> names)
    {
        var starts = app.Installed ?? new List<string> { app.Name };
        return names.Any(n => starts.Any(s => n.StartsWith(s, StringComparison.OrdinalIgnoreCase) && (n.Length == s.Length || !char.IsLetter(n[s.Length]))));
    }

    /// <summary>The known apps on this PC: installed, used with NotchHUD before, or running.</summary>
    public static List<AppInfo> OnThisPc(List<AppRecord> history)
    {
        var names = InstalledNames();
        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var p in Process.GetProcesses()) using (p) running.Add(p.ProcessName); } catch { }
        return GameList.Current.Apps.Where(a => Listed(a, names) || history.Any(r => r.Name == a.Name) || running.Any(a.Runs)).ToList();
    }
}
