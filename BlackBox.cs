using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NotchHUD;

/// <summary>What one program did in one second.</summary>
/// <param name="Cpu">Percent of the whole processor.</param>
/// <param name="Disk">MB read and written.</param>
public readonly record struct Doing(string Name, float Cpu, float Disk);

/// <summary>One second of a session: how the game ran and everything else that went on.</summary>
public sealed class Second
{
    public int At;               // seconds since the session began
    public int Fps, Worst;       // worst frame in ms
    public int Stutters;
    public string Phase = "";
    public int Cpu, Core, Gpu, Vram, Ram; // percent; Core is the busiest thread
    public int Disk;             // MB/s read by the game
    public int Driver;           // percent of one core spent in drivers (DPCs and interrupts), on the core with the most
    public int Pause;            // ms the game's Java stood still
    public int GpuTemp, CpuClock;
    public int Shaders;          // ms the game compiled shaders
    public int Own;              // percent of the processor the game took by itself
    public List<Doing> Programs = new(); // the others, busiest first
    public List<string> Started = new();
}

/// <summary>A whole session, second by second. Kept in a compressed file of its own next to the history.</summary>
public sealed class Recording
{
    public string Game { get; set; } = "";
    public string Exe { get; set; } = "";
    public DateTime Start { get; set; }
    public string Driver { get; set; } = "";   // the driver that took the most time, when that was looked into
    public string App { get; set; } = "";      // the version that recorded it, since 3.1.1

    // One column per reading: far smaller than one object per second.
    public List<int> At { get; set; } = new();
    public Dictionary<string, List<int>> Columns { get; set; } = new();
    public List<string> Names { get; set; } = new();
    public Dictionary<int, int[]> Busy { get; set; } = new();     // row -> name, CPU in tenths, MB, …
    public Dictionary<int, int[]> Started { get; set; } = new();  // row -> names
    public Dictionary<int, string> Phases { get; set; } = new();

    static readonly (string name, Func<Second, int> get, Action<Second, int> set)[] Fields =
    {
        ("fps", s => s.Fps, (s, v) => s.Fps = v), ("worst", s => s.Worst, (s, v) => s.Worst = v), ("stutters", s => s.Stutters, (s, v) => s.Stutters = v),
        ("cpu", s => s.Cpu, (s, v) => s.Cpu = v), ("core", s => s.Core, (s, v) => s.Core = v), ("gpu", s => s.Gpu, (s, v) => s.Gpu = v),
        ("vram", s => s.Vram, (s, v) => s.Vram = v), ("ram", s => s.Ram, (s, v) => s.Ram = v), ("disk", s => s.Disk, (s, v) => s.Disk = v),
        ("driver", s => s.Driver, (s, v) => s.Driver = v), ("pause", s => s.Pause, (s, v) => s.Pause = v),
        ("gputemp", s => s.GpuTemp, (s, v) => s.GpuTemp = v), ("clock", s => s.CpuClock, (s, v) => s.CpuClock = v),
        ("shaders", s => s.Shaders, (s, v) => s.Shaders = v), ("own", s => s.Own, (s, v) => s.Own = v),
    };

    [JsonIgnore] public int Count => At.Count;
    Dictionary<string, int>? _index;

    int NameOf(string name)
    {
        _index ??= Names.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
        if (_index.TryGetValue(name, out int i)) return i;
        Names.Add(name);
        return _index[name] = Names.Count - 1;
    }

    public void Add(Second s)
    {
        int row = At.Count;
        At.Add(s.At);
        foreach (var (name, get, _) in Fields)
        {
            if (!Columns.TryGetValue(name, out var c)) Columns[name] = c = new();
            c.Add(get(s));
        }
        if (s.Programs.Count > 0) Busy[row] = s.Programs.SelectMany(p => new[] { NameOf(p.Name), (int)MathF.Round(p.Cpu * 10), (int)MathF.Round(p.Disk) }).ToArray();
        if (s.Started.Count > 0) Started[row] = s.Started.Select(NameOf).ToArray();
        if (s.Phase.Length > 0) Phases[row] = s.Phase;
    }

    public Second this[int row]
    {
        get
        {
            var s = new Second { At = At[row], Phase = Phases.GetValueOrDefault(row, "") };
            foreach (var (name, _, set) in Fields)
                if (Columns.TryGetValue(name, out var c) && row < c.Count) set(s, c[row]);
            if (Busy.TryGetValue(row, out var b))
                for (int i = 0; i + 2 < b.Length; i += 3) if (b[i] >= 0 && b[i] < Names.Count) s.Programs.Add(new(Names[b[i]], b[i + 1] / 10f, b[i + 2]));
            if (Started.TryGetValue(row, out var n)) s.Started.AddRange(n.Where(i => i >= 0 && i < Names.Count).Select(i => Names[i]));
            return s;
        }
    }

    /// <summary>
    /// Versions 3.0.0 to 3.1.0 took the pauses of Java 17 and newer for a hundred times as long. Such a recording
    /// gives itself away: well over a second of standing still within one second, with frames in it.
    /// </summary>
    internal void Mend()
    {
        if (App.Length > 0 || !Columns.TryGetValue("pause", out var pause)) return;
        if (Enumerable.Range(0, Count).Any(i => pause[i] > 1200 && Value("fps", i) >= 20 && Value("worst", i) < 750))
            for (int i = 0; i < pause.Count; i++) pause[i] = (int)MathF.Round(pause[i] / 100f);
    }

    /// <summary>Percent of the processor the game took by itself. Older recordings only hold the whole and the busiest others.</summary>
    public int Own(int row)
    {
        if (Columns.ContainsKey("own")) return Value("own", row);
        int others = 0;
        if (Busy.TryGetValue(row, out var b)) for (int i = 1; i < b.Length; i += 3) others += b[i];
        return Math.Max(0, Value("cpu", row) - others / 10);
    }

    public int Value(string column, int row) => Columns.TryGetValue(column, out var c) && row >= 0 && row < c.Count ? c[row] : 0;

    // ------------------------------------------------------------ on disk

    const int Most = 20; // recordings kept

    static string Folder => Path.Combine(Log.Folder, "replays");
    static string FileOf(DateTime start) => Path.Combine(Folder, start.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".json.gz");

    public static bool Has(DateTime start) => File.Exists(FileOf(start));

    public byte[] Pack()
    {
        using var m = new MemoryStream();
        using (var z = new GZipStream(m, CompressionLevel.Fastest)) JsonSerializer.Serialize(z, this);
        return m.ToArray();
    }

    /// <summary>Writes it and removes the oldest ones. Call from a worker thread.</summary>
    public static void Save(byte[] packed, DateTime start)
    {
        if (Config.ReadOnly) return;
        try
        {
            Directory.CreateDirectory(Folder);
            string file = FileOf(start), tmp = file + ".tmp";
            File.WriteAllBytes(tmp, packed);
            File.Move(tmp, file, overwrite: true);
            foreach (string old in Directory.GetFiles(Folder, "????????-??????.json.gz").OrderDescending().Skip(Most)) File.Delete(old);
        }
        catch (Exception ex) { History.SaveFailed("the recording of the session", ex); }
    }

    public static Recording? Load(DateTime start)
    {
        try
        {
            if (!Has(start)) return null;
            using var f = File.OpenRead(FileOf(start));
            using var z = new GZipStream(f, CompressionMode.Decompress);
            var r = JsonSerializer.Deserialize<Recording>(z);
            if (r?.At == null || r.Columns == null || r.Names == null || r.Columns.Values.Any(c => c == null || c.Count < r.At.Count)) return null;
            r.Mend();
            return r;
        }
        catch (Exception ex) { Log.Write("recording: " + ex.Message); return null; }
    }
}

/// <summary>
/// Looks at every program, the drivers and the game's Java once a second while a game is in front,
/// so that a stutter can be replayed with everything that went on around it.
/// </summary>
sealed class BlackBox : IDisposable
{
    readonly record struct Before(TimeSpan Cpu, ulong Io);

    Dictionary<int, Before> _before = new();
    long _at;
    int _busy, _game;
    long[]? _driver;
    float _own = float.NaN;
    JavaPauses? _java;
    readonly Dictionary<string, long> _seen = new(StringComparer.OrdinalIgnoreCase);

    public Recording? Tape { get; private set; }
    /// <summary>The drivers took much of a core this many seconds.</summary>
    public int DriverSeconds { get; private set; }
    readonly object _gate = new();

    static readonly HashSet<string> Quiet = new(StringComparer.OrdinalIgnoreCase) { "Idle", "System", "Memory Compression", "Registry", "NotchHUD", "conhost", "backgroundTaskHost", "RuntimeBroker", "dllhost", "svchost", "WmiPrvSE", "smartscreen", "SearchProtocolHost", "SearchFilterHost" };

    public void Begin(string game, string exe, DateTime start, int pid, bool java)
    {
        lock (_gate)
        {
            Tape = new Recording { Game = game, Exe = exe, Start = start, App = Updater.CurrentText };
            _before = new();
            _at = 0;
            _game = pid;
            _driver = null;
            _seen.Clear();
            DriverSeconds = 0;
            _java?.Dispose();
            _java = java ? new JavaPauses(pid) : null;
        }
    }

    /// <summary>Adds a second. What the caller knows is filled in already; the rest is measured on a worker thread.</summary>
    public void Look(Second s, Sensors m)
    {
        if (Tape == null || Interlocked.Exchange(ref _busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                lock (_gate)
                {
                    if (Tape == null) return;
                    Measure(s);
                    s.Own = float.IsNaN(_own) ? 0 : (int)MathF.Round(_own);
                    (m.JavaPauseMs, m.DriverPct, m.OwnCpu) = (s.Pause, s.Driver, _own);
                    m.JavaAbout = _java?.About ?? "";
                    var other = s.Programs.OrderByDescending(p => p.Disk).FirstOrDefault();
                    (m.OtherDiskMBs, m.OtherDiskName) = (other.Disk, other.Name ?? "");
                    if (s.Started.Count > 0) (m.StartedName, m.StartedAt) = (s.Started[0], Environment.TickCount64);
                    if (s.Driver >= 25) DriverSeconds++;
                    if (Tape.Count < 43_200) Tape.Add(s); // twelve hours
                }
            }
            catch (Exception ex) { Log.Write("recorder: " + ex.Message); }
            finally { Volatile.Write(ref _busy, 0); }
        });
    }

    void Measure(Second s)
    {
        long now = Environment.TickCount64;
        double sec = (now - _at) / 1000.0;
        bool known = _at > 0 && sec is > 0.4 and < 10;
        var next = new Dictionary<int, Before>(_before.Count + 16);
        var sum = new Dictionary<string, (double cpu, double io)>(StringComparer.OrdinalIgnoreCase);
        _own = float.NaN;
        foreach (var p in Processes.All())
        {
            next[p.Pid] = new(p.Cpu, p.IoBytes);
            bool old = _before.TryGetValue(p.Pid, out var b);
            if (p.Pid == _game && known && old) _own = (float)Math.Clamp((p.Cpu - b.Cpu).TotalSeconds / (sec * Environment.ProcessorCount) * 100, 0, 100);
            if (p.Pid <= 4 || p.Pid == _game || p.Pid == Environment.ProcessId) continue;
            if (known && !old && !Quiet.Contains(p.Name))
            {
                // A launcher that starts the same helper every few seconds is told once a minute.
                if (now - _seen.GetValueOrDefault(p.Name, -100_000) > 60_000 && s.Started.Count < 4) s.Started.Add(p.Name);
                _seen[p.Name] = now;
            }
            if (!known) continue;
            // The first second of a new program is all its own.
            double cpu = (p.Cpu - (old ? b.Cpu : TimeSpan.Zero)).TotalSeconds / (sec * Environment.ProcessorCount) * 100;
            double io = (p.IoBytes >= (old ? b.Io : 0) ? p.IoBytes - (old ? b.Io : 0) : 0) / sec / 1048576;
            if (cpu < 0.1 && io < 1) continue;
            var t = sum.GetValueOrDefault(p.Name);
            sum[p.Name] = (t.cpu + cpu, t.io + io);
        }
        (_before, _at) = (next, now);
        s.Programs = sum.Where(p => p.Value.cpu >= 0.5 || p.Value.io >= 3).OrderByDescending(p => p.Value.cpu + p.Value.io / 20).Take(5)
            .Select(p => new Doing(p.Key, (float)p.Value.cpu, (float)p.Value.io)).ToList();
        s.Driver = Drivers(sec, known);
        s.Pause = _java?.Take() ?? 0;
    }

    /// <summary>Share of a core that drivers took in the last second, on the core where it was the most.</summary>
    int Drivers(double sec, bool known)
    {
        const int Size = 48; // idle, kernel, user, DPC, interrupt, count
        int n = Environment.ProcessorCount;
        IntPtr mem = Marshal.AllocHGlobal(Size * n);
        try
        {
            if (NtQuerySystemInformation(8, mem, Size * n, out int got) != 0) return 0;
            n = Math.Min(n, got / Size);
            var time = new long[n];
            for (int i = 0; i < n; i++) time[i] = Marshal.ReadInt64(mem, i * Size + 24) + Marshal.ReadInt64(mem, i * Size + 32);
            int most = 0;
            if (known && _driver?.Length == n)
                for (int i = 0; i < n; i++) most = Math.Max(most, (int)Math.Clamp((time[i] - _driver[i]) / (sec * 1e7) * 100, 0, 100));
            _driver = time;
            return most;
        }
        finally { Marshal.FreeHGlobal(mem); }
    }

    /// <summary>Ends the recording and returns it packed, or null when it is too short to keep.</summary>
    public byte[]? End(out DateTime start)
    {
        lock (_gate)
        {
            var t = Tape;
            Tape = null;
            _java?.Dispose();
            _java = null;
            start = t?.Start ?? default;
            return t is { Count: >= 60 } ? t.Pack() : null;
        }
    }

    /// <summary>The recording so far, for a look while the game still runs.</summary>
    public Recording? Copy()
    {
        lock (_gate) return Tape is { Count: > 0 } t ? JsonSerializer.Deserialize<Recording>(JsonSerializer.SerializeToUtf8Bytes(t)) : null;
    }

    public void Named(string driver) { lock (_gate) if (Tape != null) Tape.Driver = driver; }

    public void Dispose() { lock (_gate) { _java?.Dispose(); _java = null; Tape = null; } }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int size, out int needed);
}

/// <summary>
/// How long a game written in Java (Minecraft) stood still while Java tidied up its memory. Every Java keeps
/// these counters in a small file that other programs may read, the one the "jstat" tool uses.
/// </summary>
sealed class JavaPauses : IDisposable
{
    readonly int _pid;
    string? _file;
    long _tryAt, _last = -1, _hz = 10_000_000;
    int[] _spots = Array.Empty<int>();
    int _hzSpot = -1, _runSpot = -1, _version;

    /// <summary>Version, collector and the most memory the game may take: "17 G1 16". "" until it is known.</summary>
    public string About { get; private set; } = "";

    /// <summary>What it measures: every stop of the program, or only the work of the collectors.</summary>
    public string Source { get; private set; } = "";

    public JavaPauses(int pid) => _pid = pid;

    /// <summary>Milliseconds of standing still since the last call.</summary>
    public int Take()
    {
        try
        {
            if (_file == null)
            {
                if (Environment.TickCount64 < _tryAt) return 0;
                _tryAt = Environment.TickCount64 + 60_000;
                _file = Directory.GetDirectories(Path.GetTempPath(), "hsperfdata_*").Select(d => Path.Combine(d, _pid.ToString())).FirstOrDefault(File.Exists);
                if (_file == null) return 0; // switched off by the launcher's Java arguments
            }
            byte[] data = Read(_file);
            if (_spots.Length == 0 && !Find(data)) return 0;
            if (_hzSpot >= 0) _hz = Math.Max(1, BitConverter.ToInt64(data, _hzSpot));
            long ticks = _spots.Sum(i => BitConverter.ToInt64(data, i));
            long passed = _last < 0 ? 0 : ticks - _last;
            _last = ticks;
            long perSecond = Source == "stops" ? PerSecond(_version, _hz, ticks + (_runSpot >= 0 ? BitConverter.ToInt64(data, _runSpot) : 0), Age()) : _hz;
            return (int)Math.Clamp(passed * 1000.0 / perSecond, 0, 10_000);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { _file = null; _spots = Array.Empty<int>(); return 0; }
    }

    /// <summary>
    /// What the times are counted in. Java 8 counts them in ticks of its clock, newer ones in nanoseconds, which is a
    /// hundred times as much and nowhere written down. Running and standing still cannot have taken longer than the
    /// game has been open: when they seem to, it is nanoseconds whatever the version says.
    /// </summary>
    internal static long PerSecond(int version, long hz, long total, double age) =>
        version >= 13 || age > 1 && total / (double)hz > age * 3 ? 1_000_000_000 : hz;

    /// <summary>Seconds the game has been open, 0 when Windows does not say.</summary>
    double Age()
    {
        if (_started == default)
            try { using var p = System.Diagnostics.Process.GetProcessById(_pid); _started = p.StartTime.ToUniversalTime(); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { _started = DateTime.MaxValue; }
        return Math.Max(0, (DateTime.UtcNow - _started).TotalSeconds);
    }
    DateTime _started;

    static byte[] Read(string file)
    {
        using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var data = new byte[Math.Min(f.Length, 256 * 1024)];
        f.ReadExactly(data);
        return data;
    }

    bool Find(byte[] data)
    {
        var all = Counters(data);
        if (all.TryGetValue("sun.os.hrt.frequency", out int hz)) _hzSpot = hz;
        if (all.TryGetValue("sun.rt.applicationTime", out int run)) _runSpot = run;
        _version = Version(data);
        About = Describe(data, all, _version);
        // Standing still, and the wait until the last thread has stopped.
        if (all.TryGetValue("sun.rt.safepointTime", out int stop)) (_spots, Source) = (all.TryGetValue("sun.rt.safepointSyncTime", out int sync) ? new[] { stop, sync } : new[] { stop }, "stops");
        else (_spots, Source) = (all.Where(c => c.Key.StartsWith("sun.gc.collector.") && c.Key.EndsWith(".time")).Select(c => c.Value).ToArray(), "collectors");
        return _spots.Length > 0;
    }

    /// <summary>8, 17, 21…, or 0 when the file does not say.</summary>
    internal static int Version(byte[] data)
    {
        string text = Text(data, "java.property.java.vm.specification.version"); // "1.8", "17"
        return int.TryParse(text.StartsWith("1.") ? text[2..] : text, out int v) ? v : 0;
    }

    static string Text(byte[] data, string name)
    {
        if (!Counters(data, 'B').TryGetValue(name, out int at)) return "";
        int end = Array.IndexOf(data, (byte)0, at);
        return end < at ? "" : Encoding.ASCII.GetString(data, at, Math.Min(end - at, 60));
    }

    static string Describe(byte[] data, Dictionary<string, int> all, int version)
    {
        string name = Text(data, "sun.gc.collector.0.name") + Text(data, "sun.gc.collector.2.name");
        string collector = name.StartsWith("G1") ? "G1" : name.StartsWith('Z') ? "ZGC" : name.StartsWith("Shenandoah") ? "Shenandoah" : name.StartsWith("PS") ? "Parallel" : name.StartsWith("Serial") || name.StartsWith("Copy") ? "Serial" : "";
        if (version == 0 || collector.Length == 0) return "";
        long Most(int g) => all.TryGetValue($"sun.gc.generation.{g}.maxCapacity", out int at) ? BitConverter.ToInt64(data, at) : 0;
        // These two share the memory out between young and old; for the others each may take all of it.
        long bytes = collector is "Parallel" or "Serial" ? Most(0) + Most(1) : Math.Max(Most(0), Most(1));
        return $"{version} {collector} {Math.Round(bytes / 1073741824.0):0}";
    }

    /// <summary>Name and position of every number in the file, or of every text.</summary>
    internal static Dictionary<string, int> Counters(byte[] d, char kind = 'J')
    {
        var found = new Dictionary<string, int>();
        // Magic number, then the byte order (1: as on every PC) and the version.
        if (d.Length < 32 || d[0] != 0xCA || d[1] != 0xFE || d[2] != 0xC0 || d[3] != 0xC0 || d[4] != 1 || d[5] != 2) return found;
        int at = BitConverter.ToInt32(d, 24), n = BitConverter.ToInt32(d, 28);
        for (int i = 0; i < n && at >= 32 && at + 20 <= d.Length; i++)
        {
            int length = BitConverter.ToInt32(d, at), name = at + BitConverter.ToInt32(d, at + 4), vector = BitConverter.ToInt32(d, at + 8), value = at + BitConverter.ToInt32(d, at + 16);
            if (length < 20) break;
            if (vector == 0 == (kind == 'J') && d[at + 12] == (byte)kind && name > at && name < d.Length && value > at && value + 8 <= d.Length)
            {
                int end = Array.IndexOf(d, (byte)0, name);
                if (end > name) found[Encoding.ASCII.GetString(d, name, end - name)] = value;
            }
            at += length;
        }
        return found;
    }

    public void Dispose() { }
}
