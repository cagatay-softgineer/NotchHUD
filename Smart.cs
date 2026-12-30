using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NotchHUD;

/// <summary>One finished play session or benchmark run.</summary>
public sealed class SessionRecord
{
    public string Kind { get; set; } = "session"; // session | benchmark
    public string Game { get; set; } = "";
    public string Exe { get; set; } = "";
    /// <summary>For a program NotchHUD does not know: the store or the publisher that put a name on it. Null otherwise and before 3.13.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Origin? Origin { get; set; }
    public DateTime Start { get; set; }
    public int Seconds { get; set; }
    public float Avg { get; set; }
    public float Low1 { get; set; }
    public float Low01 { get; set; }
    public int Stutters { get; set; }
    public int Smoothness { get; set; }
    public string StutterCause { get; set; } = "";
    public float MaxCpuTemp { get; set; }
    public float MaxGpuTemp { get; set; }
    public float AvgGpuLoad { get; set; }
    public float PeakVramMB { get; set; }
    public string Limit { get; set; } = "";       // what held the frame rate back most of the time
    public string Note { get; set; } = "";        // one-sentence debrief
    public int ThrottleSeconds { get; set; }      // time the CPU or GPU spent slowing itself down
    public string ThrottleWhat { get; set; } = ""; // e.g. "CPU heat", "GPU heat", "GPU power limit"
    public float MaxCpuClockMHz { get; set; }
    public float AvgPing { get; set; }
    public float MaxPing { get; set; }
    public float PingLoss { get; set; }           // percent of pings that got no reply
    public List<string> Events { get; set; } = new(); // "m:ss  what happened", in order

    // Left out of the numbers above (Seconds is gameplay only).
    public int LoadingSeconds { get; set; }
    public int CutsceneSeconds { get; set; }
    public int MenuSeconds { get; set; }
    public int Loads { get; set; }
    public int Cutscenes { get; set; }
    public int Freezes { get; set; }

    public bool CutShort { get; set; }            // the PC or NotchHUD stopped before the game did
    public string CutReason { get; set; } = "";   // why, as far as Windows logged it
    public string CutFix { get; set; } = "";
    public string Cpu { get; set; } = "";         // parts it ran on; "" in records from before 1.7
    public string Gpu { get; set; } = "";

    // From 1.8 on, for the learner. Null or empty in older records.
    public string App { get; set; } = "";         // NotchHUD version
    /// <summary>Until 3.4.4 every frame above 0.2 s counted as long as the longest one: lows after long stutters are too low in older records.</summary>
    [JsonIgnore] public bool TrueLows => Version.TryParse(App, out var v) && v >= FirstTrueLows;
    static readonly Version FirstTrueLows = new(3, 4, 4);
    public string Driver { get; set; } = "";      // graphics driver
    public string GameVersion { get; set; } = "";
    public string Windows { get; set; } = "";     // build number
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<int>? Curve { get; set; } // average FPS per CurveSec seconds
    public int CurveSec { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, int>? Busy { get; set; } // background program -> seconds it was busy
    public int LowMemorySeconds { get; set; }

    // From 1.9 on. 0 or empty in older records.
    public float StutterLift { get; set; }        // stutters came this many times as often during StutterCause
    public int StutterShare { get; set; }         // percent of them it accounts for
    public string Java { get; set; } = "";          // version, collector and most memory in GB, for games written in Java
    public string StutterAlso { get; set; } = "";   // what the stutters without StutterCause go together with
    public int StutterAlsoShare { get; set; }
    public string StutterMaybe { get; set; } = "";  // most came with it, but the session was too short to be sure
    public string StutterUnsure { get; set; } = ""; // was there nearly the whole time, so it could not be compared
    public float Held95 { get; set; }             // FPS reached or beaten 95% of the time
    public float VramTotalMB { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, int[]>? Forecasts { get; set; } // alert key -> made, came true

    // From 2.0 on.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? Settings { get; set; } // the game's settings: key -> value

    // From 3.0 on.
    public string Build { get; set; } = "";       // Steam's number for the version, or the mods of a Minecraft pack

    // From 3.1 on: size of the game's picture in pixels, 0 when unknown.
    public int Width { get; set; }
    public int Height { get; set; }
}

/// <summary>What is normal for one game on this PC, learned from earlier sessions.</summary>
public sealed record Baseline(int Sessions, float Avg, float Low1, float MaxCpu, float MaxGpu)
{
    public string Word => Sessions >= 2 ? "your usual" : "last time";

    /// <summary>Four out of five sessions end up between these. 0 when nothing was learned.</summary>
    public float Lo { get; init; }
    public float Hi { get; init; }
    /// <summary>-1 while there is too little to go by.</summary>
    public float StuttersPerMin { get; init; } = -1;
}

static class History
{
    static string FilePath => Path.Combine(Log.Folder, "history.json");
    static string UnfinishedPath => Path.Combine(Log.Folder, "session.json");
    static List<SessionRecord>? _cache;
    static readonly object Gate = new();

    /// <summary>The live list. Only for the window's own thread; others take a <see cref="Snapshot"/>.</summary>
    public static List<SessionRecord> All()
    {
        lock (Gate)
        {
            if (_cache != null) return _cache;
            var list = SafeFile.Read<List<SessionRecord>>(FilePath) ?? new List<SessionRecord>();
            list.RemoveAll(r => r == null);
            // The smoothness formula changed in 1.7. Everything it needs is stored, so older
            // sessions are scored again and stay comparable with new ones.
            foreach (var r in list) Rescore(r);
            return _cache = list;
        }
    }

    public static List<SessionRecord> Snapshot()
    {
        lock (Gate) return All().ToList();
    }

    static void Rescore(SessionRecord r)
    {
        int score = Math.Max(0, Advisor.ScoreOf(r.Avg, r.Low1, r.Seconds > 0 ? r.Stutters / (r.Seconds / 60f) : 0));
        if (score == r.Smoothness) return;
        string before = Advisor.Quality(r.Smoothness), after = Advisor.Quality(score);
        r.Smoothness = score;
        if (r.Note.StartsWith(before + " ", StringComparison.Ordinal)) r.Note = after + r.Note[before.Length..];
    }

    // ------------------------------------------------ parts of the PC

    /// <summary>The parts sessions are recorded on now. Set once the sensors have recognised them.</summary>
    public static volatile string CpuNow = "", GpuNow = "";

    /// <summary>Ran on the parts in the PC now, as far as is known, so its frame rates can be compared.</summary>
    public static bool SamePc(SessionRecord r) => SameParts(r, CpuNow, GpuNow);

    public static bool SameParts(SessionRecord r, string cpu, string gpu) =>
        (r.Gpu.Length == 0 || gpu.Length == 0 || r.Gpu == gpu) && (r.Cpu.Length == 0 || cpu.Length == 0 || r.Cpu == cpu);

    /// <summary>Marks sessions that do not say what they ran on with the parts that were in the PC until now.</summary>
    public static void StampHardware(string cpu, string gpu)
    {
        foreach (var r in All())
        {
            if (r.Cpu.Length == 0) r.Cpu = cpu;
            if (r.Gpu.Length == 0) r.Gpu = gpu;
        }
        Save();
    }

    // ------------------------------------------------ a session that never ended

    /// <summary>Keeps the running session on disk, so a crash or power cut does not lose it.</summary>
    public static void SaveUnfinished(SessionRecord r)
    {
        try { SafeFile.Write(UnfinishedPath, JsonSerializer.Serialize(r)); }
        catch (Exception ex) { SaveFailed("the running session", ex); }
    }

    public static void ClearUnfinished()
    {
        try { File.Delete(UnfinishedPath); File.Delete(UnfinishedPath + ".bak"); } catch { }
    }

    /// <summary>Moves a session left over from a crash into the history. Returns it, or null.</summary>
    public static SessionRecord? RecoverUnfinished()
    {
        if (!File.Exists(UnfinishedPath) && !File.Exists(UnfinishedPath + ".bak")) return null;
        var r = SafeFile.Read<SessionRecord>(UnfinishedPath);
        if (r == null && File.Exists(UnfinishedPath)) Problems.Happened("own-damaged", "The session that was running when the PC stopped could not be read, so it is lost", 1, same: "session.json");
        if (r == null || r.Seconds < 60 || All().Any(x => x.Start == r.Start && x.Exe == r.Exe)) { ClearUnfinished(); return null; }
        r.CutShort = true;
        LostAt = File.GetLastWriteTime(File.Exists(UnfinishedPath) ? UnfinishedPath : UnfinishedPath + ".bak");
        r.Note = r.Note.TrimEnd('.') + ". Cut short: the PC or NotchHUD stopped while the game was running.";
        Add(r);
        ClearUnfinished();
        return r;
    }

    /// <summary>When the recovered session was last saved: what ended it came right after.</summary>
    public static DateTime LostAt { get; private set; }

    /// <summary>Adds the reason to a session that was cut short, once Windows' logs have been read.</summary>
    public static void Explained(SessionRecord r, Reason reason)
    {
        lock (Gate)
        {
            (r.CutReason, r.CutFix) = (reason.Short, reason.Fix.Length > 0 ? reason.Fix[0] : "");
            r.Note = r.Note.Replace("Cut short: the PC or NotchHUD stopped while the game was running.", $"Cut short: {reason.Short}.");
        }
        Save();
    }

    public static void Remove(IEnumerable<SessionRecord> records)
    {
        var gone = records.ToHashSet();
        lock (Gate) All().RemoveAll(gone.Contains);
        Save();
        Learner.StudySoon();
    }

    /// <summary>The most recent earlier record for the same game and kind.</summary>
    public static SessionRecord? LastFor(string exe, string kind) =>
        All().LastOrDefault(r => r.Kind == kind && SamePc(r) && string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));

    /// <summary>Median of the last few real sessions of a game.</summary>
    public static Baseline? BaselineFor(string exe)
    {
        var list = All().Where(r => r.Kind == "session" && r.Seconds >= 120 && r.Avg > 0 && SamePc(r)
                                    && string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase))
                        .TakeLast(8).ToList();
        if (list.Count == 0) return null;
        return new Baseline(list.Count, Median(list.Select(r => r.Avg)), Median(list.Select(r => r.Low1)),
            Median(list.Select(r => r.MaxCpuTemp)), Median(list.Select(r => r.MaxGpuTemp)));
    }

    /// <summary>
    /// Long-term drift for a game: the last three sessions against the ones
    /// before them. Null when there is too little history or nothing changed.
    /// </summary>
    public static Check? Drift(string exe)
    {
        var list = Snapshot().Where(r => r.Kind == "session" && r.Seconds >= 120 && r.Avg > 0 && SamePc(r)
                                    && string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase)).ToList();
        if (list.Count < 6) return null;
        var recent = list.TakeLast(3).ToList();
        var older = list.Take(list.Count - 3).TakeLast(6).ToList();

        float tempNow = Median(recent.Where(r => r.MaxGpuTemp > 0).Select(r => r.MaxGpuTemp));
        float tempThen = Median(older.Where(r => r.MaxGpuTemp > 0).Select(r => r.MaxGpuTemp));
        if (tempNow > 0 && tempThen > 0 && tempNow - tempThen >= 5)
            return new Check(false, $"GPU peaks {tempNow - tempThen:0}° hotter than in earlier sessions. Check for dust", "pre-shift");

        float fpsNow = Median(recent.Select(r => r.Avg)), fpsThen = Median(older.Select(r => r.Avg));
        if (fpsThen <= 0) return null;
        float d = (fpsNow - fpsThen) / fpsThen * 100f;
        if (d <= -8) return new Check(false, $"FPS in this game is down {-d:0}% compared with earlier sessions", "pre-shift");
        if (d >= 8) return new Check(true, $"FPS in this game is up {d:0}% compared with earlier sessions");
        return null;
    }

    static float Median(IEnumerable<float> values)
    {
        var v = values.OrderBy(x => x).ToList();
        return v.Count == 0 ? 0 : v[v.Count / 2];
    }

    public static void Add(SessionRecord r)
    {
        lock (Gate)
        {
            var all = All();
            all.Add(r);
            if (all.Count > 1000) all.RemoveRange(0, all.Count - 1000);
        }
        Save();
        Learner.StudySoon();
    }

    static void Save()
    {
        if (Config.ReadOnly) return;
        lock (Gate)
        {
            try
            {
                SafeFile.Write(FilePath, JsonSerializer.Serialize(All(), new JsonSerializerOptions { WriteIndented = true }));
                _unsaved = false;
                Problems.Over("own-save", "the history");
            }
            catch (Exception ex) { _unsaved = true; SaveFailed("the history", ex); }
        }
    }

    static bool _unsaved;

    /// <summary>Tries a save that failed again. Call now and then.</summary>
    public static void Retry() { if (_unsaved) Save(); }

    internal static void SaveFailed(string what, Exception ex)
    {
        var r = Explain.File(ex);
        Log.Write($"saving {what} failed: {ex.Message}");
        Problems.Going("own-save", $"Could not save {what}: {r.Short}", 2, r.Why, r.Fix.Append(Guide.Find("own-save")!.Fix[^1]).ToArray(), tell: true, same: what);
    }
}

/// <summary>Running maxima and averages for a session or a benchmark.</summary>
sealed class Acc
{
    public float MaxCpu, MaxGpu, PeakVram, MaxCpuClock;
    double _gpuLoadSum;
    int _n, _gpuBound, _cpuBound, _capped, _throttle, _cpuHeat, _gpuHeat, _gpuPower;

    public int ThrottleSeconds => _throttle;

    /// <summary>Background programs that were busy, with the seconds they were.</summary>
    public readonly Dictionary<string, int> Busy = new(StringComparer.OrdinalIgnoreCase);
    public int LowMemorySeconds;

    double _pingSum;
    int _pingN, _pingLost;
    public float MaxPing;
    public float AvgPing => _pingN > 0 ? (float)(_pingSum / _pingN) : 0;
    public float PingLoss => _pingN + _pingLost > 0 ? _pingLost * 100f / (_pingN + _pingLost) : 0;

    public void AddPing(float ms)
    {
        if (float.IsNaN(ms)) { _pingLost++; return; }
        _pingSum += ms;
        _pingN++;
        if (ms > MaxPing) MaxPing = ms;
    }

    /// <summary>What throttled the most this session, or "".</summary>
    public string ThrottleWhat
    {
        get
        {
            int max = Math.Max(_cpuHeat, Math.Max(_gpuHeat, _gpuPower));
            if (max == 0) return "";
            return max == _cpuHeat ? "CPU heat" : max == _gpuHeat ? "GPU heat" : "GPU power limit";
        }
    }

    public void Add(Sensors m, string tag)
    {
        if (m.HogPct >= 8 && m.HogName is { Length: > 0 } hog && (Busy.Count < 40 || Busy.ContainsKey(hog)))
            Busy[hog] = Busy.GetValueOrDefault(hog) + 1;
        if (m.RamPct >= 90) LowMemorySeconds++;
        if (m.CpuClockMHz > MaxCpuClock) MaxCpuClock = m.CpuClockMHz;
        if (m.CpuThrottle.Length > 0 || m.GpuThrottle.Length > 0) _throttle++;
        if (m.CpuThrottle.Length > 0) _cpuHeat++;
        if (m.GpuThrottle == "thermal") _gpuHeat++;
        else if (m.GpuThrottle == "power") _gpuPower++;
        if (m.CpuTemp > MaxCpu) MaxCpu = m.CpuTemp;
        if (m.GpuTemp > MaxGpu) MaxGpu = m.GpuTemp;
        if (m.VramUsedMB > PeakVram) PeakVram = m.VramUsedMB;
        if (!float.IsNaN(m.GpuLoad)) { _gpuLoadSum += m.GpuLoad; _n++; }
        if (tag == Advisor.GpuBound) _gpuBound++;
        else if (tag == Advisor.CpuBound) _cpuBound++;
        else if (tag == Advisor.Capped) _capped++;
    }

    public float AvgGpuLoad => _n > 0 ? (float)(_gpuLoadSum / _n) : 0;

    public string Limit
    {
        get
        {
            int max = Math.Max(_gpuBound, Math.Max(_cpuBound, _capped));
            if (max == 0) return "";
            return max == _gpuBound ? "GPU" : max == _cpuBound ? "CPU" : "Cap";
        }
    }
}

/// <param name="Quiet">Goes on the session's timeline but does not pop up: the same thing was shown recently.</param>
/// <param name="Key">Its entry in the <see cref="Guide"/>, where why it happens and the fix are.</param>
public sealed record Alert(string Key, string Title, string Detail, Color Color, bool Quiet = false)
{
    /// <summary>The reason this time, when more is known than the guide says.</summary>
    public string Why { get; init; } = "";
}

/// <summary>
/// The "smart" part: watches the live numbers, works out what is holding the
/// frame rate back, learns what is normal for each game, ties stutters to
/// their likely cause, predicts trouble before it arrives, and writes short
/// plain-language advice.
/// </summary>
sealed class Advisor
{
    public const string GpuBound = "GPU-BOUND", CpuBound = "CPU-BOUND", Capped = "CAPPED";

    public string Tag { get; private set; } = "";
    public readonly List<string> Insights = new();
    public Baseline? Base;

    /// <summary>What earlier sessions taught about this game.</summary>
    public Knowledge Know = Knowledge.None;

    /// <summary>Forecasts made this session and how many came true: alert key -> made, came true.</summary>
    public Dictionary<string, int[]> Forecasts { get; private set; } = new();
    readonly List<(string key, int until)> _open = new();

    /// <summary>Live smoothness, 0-100: how even the frame pacing is.</summary>
    public int Score { get; private set; } = -1;

    float _gpuEma = -1, _jitterEma = -1;
    int _vramHigh, _cpuHot, _gpuHot, _drop, _hog, _ramHigh, _pendingCount, _lastStutters, _samples;
    int _freezeSeq = -1, _halved, _hz = -1;
    string _pendingTag = "";
    bool _baselineAlerted;
    readonly Dictionary<string, (long at, int count)> _lastFired = new();
    int _heatRising;
    readonly float[] _cpuTrend = new float[64];
    VramForecast _filling = new();

    public void Reset()
    {
        Tag = "";
        _pendingTag = "";
        Insights.Clear();
        Base = null;
        Know = Knowledge.None;
        Forecasts = new();
        _open.Clear();
        Score = -1;
        _gpuEma = _jitterEma = -1;
        _vramHigh = _cpuHot = _gpuHot = _drop = _hog = _ramHigh = _samples = _halved = _heatRising = 0;
        _freezeSeq = _hz = _lastStutters = -1;
        _lastShader = -1;
        _baselineAlerted = false;
        _lastFired.Clear();
        _detective = new();
        _filling = new();
        _loading = false;
    }

    Detective _detective = new();
    bool _loading;
    double _lastShader = -1;

    /// <summary>What stutters go together with this session.</summary>
    public Clue Clue(bool final = false) => _detective.Find(final);

    public static int ScoreOf(float avg, float low1, float stuttersPerMin)
    {
        if (avg <= 0 || low1 <= 0) return -1;
        // Half is how even the pacing is (1% low against the average), half how low the lows
        // really go: dipping to 90 FPS is far less visible than dipping to 30. Stutters then
        // take off up to 30 points, the first few per minute counting the most.
        float even = Math.Clamp((low1 / avg - 0.15f) / 0.65f, 0f, 1f);
        float floor = Math.Clamp((low1 - 20f) / 70f, 0f, 1f);
        float penalty = 30f * (1f - MathF.Exp(-Math.Max(0, stuttersPerMin) / 8f));
        return (int)Math.Clamp(even * 50f + floor * 50f - penalty, 0f, 100f);
    }

    public static string Quality(int score) => score >= 80 ? "Smooth" : score >= 55 ? "Mostly smooth" : "Rough";

    public static int ScoreOf(Hist h) =>
        ScoreOf(h.AvgFps, h.LowFps(0.01), h.Seconds > 0 ? (float)(h.Stutters / (h.Seconds / 60.0)) : 0);

    /// <summary>Change per second over the last half minute.</summary>
    float Slope(float[] ring, int seconds = 30)
    {
        if (_samples < 31) return 0;
        float now = ring[(_samples - 1) & 63], then = ring[(_samples - 1 - seconds) & 63];
        return float.IsNaN(now) || float.IsNaN(then) ? 0 : (now - then) / seconds;
    }

    /// <summary>Call once a second while the game is in the foreground.</summary>
    public Alert? Update(in FrameStats st, Sensors m, long sessionAgeMs, Hist? session)
    {
        float gpu = m.GpuLoad, vramPct = m.VramPct, cpuT = m.CpuTemp, gpuT = m.GpuTemp;
        // Loading screens, cutscenes and menus are not gameplay: no verdicts, drops or stutter alerts.
        bool scene = st.Phase is { Length: > 0 };
        if (_hz < 0)
        {
            try { _hz = Preflight.DisplayRefresh().hz; } catch { _hz = 0; }
        }
        if (!float.IsNaN(gpu)) _gpuEma = _gpuEma < 0 ? gpu : _gpuEma + (gpu - _gpuEma) * 0.3f;
        if (st.FramesLastSec >= 10) _jitterEma = _jitterEma < 0 ? st.Jitter : _jitterEma + (st.Jitter - _jitterEma) * 0.3f;

        _cpuTrend[_samples & 63] = cpuT;
        _samples++;

        Score = ScoreOf(st.Average, st.Low1, st.Stutters10s * 6f);

        // What is limiting the frame rate right now? A verdict has to hold for
        // a few seconds before it replaces the current one.
        bool steady = _jitterEma >= 0 && _jitterEma < 0.06f;
        if (_gpuEma >= 0 && !scene)
        {
            string verdict = _gpuEma >= 93 ? GpuBound
                : _gpuEma < 88 && steady ? Capped
                : _gpuEma < 85 ? CpuBound
                : Tag;
            if (verdict == Tag) _pendingTag = "";
            else if (verdict == _pendingTag) { if (++_pendingCount >= 4 || Tag.Length == 0) Tag = verdict; }
            else { _pendingTag = verdict; _pendingCount = 1; if (Tag.Length == 0) Tag = verdict; }
        }

        // Note what was going on in every second, with a stutter or without.
        if (session != null)
        {
            // Counted as they happen: the session's own count comes a second or two later, next to the wrong readings.
            int fresh = _lastStutters < 0 ? 0 : st.SpikeSeq - _lastStutters;
            _lastStutters = st.SpikeSeq;
            m.ShaderMs = _lastShader < 0 ? 0 : (int)Math.Clamp(st.ShaderMs - _lastShader, 0, 10_000);
            _lastShader = st.ShaderMs;
            if (_loading && !scene) _detective.Loaded();
            _loading = st.Phase == "loading";
            if (!scene && st.FramesLastSec > 0) _detective.Add(Math.Max(0, fresh), st.SpikePeriodMs > 0, m);
            m.GameBurst = !scene && _detective.Bursting;
        }

        _vramHigh = vramPct >= 95 ? _vramHigh + 1 : 0;
        float cpuHotAt = m.CpuHotAt, gpuHotAt = m.GpuHotAt; // from the limits of the parts in this PC
        _cpuHot = cpuT >= cpuHotAt ? _cpuHot + 1 : 0;
        _gpuHot = gpuT >= gpuHotAt ? _gpuHot + 1 : 0;
        _ramHigh = m.RamPct >= 93 ? _ramHigh + 1 : 0;
        // A steady low frame rate with an idle GPU is a menu or a frame cap, not a drop.
        bool deliberate = scene || steady && _gpuEma < 88;
        _drop = !deliberate && st.Average > 0 && st.Current > 0 && st.Current < st.Average * 0.6f ? _drop + 1 : 0;
        _hog = m.HogPct >= 8 ? _hog + 1 : 0;

        // Predictions from the last half minute.
        float cpuSlope = Slope(_cpuTrend);
        // A chip under a new load heats up fast, then levels off. Only a climb that is still
        // going at the same rate, and has been for a while, is heading for the limit.
        bool climbing = cpuSlope > 0.05f && Slope(_cpuTrend, 10) >= cpuSlope * 0.8f && cpuT >= cpuHotAt - 10 && cpuT < cpuHotAt;
        _heatRising = climbing ? _heatRising + 1 : 0;
        float heatEta = _heatRising >= 10 ? (cpuHotAt - cpuT) / cpuSlope : float.NaN;
        float vramEta = scene ? float.NaN : _filling.Update(m.VramUsedMB, m.VramTotalMB, Know);

        // Did an earlier forecast come true?
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            var (key, until) = _open[i];
            bool hit = key == Learner.Heat ? cpuT >= cpuHotAt : vramPct >= 95;
            if (!hit && _samples < until) continue;
            var score = Forecasts[key];
            score[0]++;
            if (hit) score[1]++;
            else if (key == Learner.Vram) _filling.WasWrong();
            _open.RemoveAt(i);
        }

        // How does this session compare with what is normal for this game?
        float vsUsual = float.NaN;
        if (Base != null && Base.Avg > 0 && session != null && session.Seconds >= 120)
            vsUsual = (session.AvgFps - Base.Avg) / Base.Avg * 100f;

        // V-Sync on a fixed-refresh screen drops a game that cannot hold the
        // refresh rate to exactly half of it: steady, GPU maxed, at hz / 2.
        float half = _hz / 2f;
        _halved = !scene && _hz >= 50 && st.FramesLastSec >= 10 && st.Jitter < 0.05f && _gpuEma >= 85
                  && Math.Abs(st.Current - half) <= half * 0.04f ? _halved + 1 : 0;

        BuildInsights(st, m, session, heatEta, vramEta, vsUsual);

        // A freeze is announced whenever it happens, even early on.
        if (_freezeSeq < 0) _freezeSeq = st.FreezeSeq;
        else if (st.FreezeSeq != _freezeSeq)
        {
            _freezeSeq = st.FreezeSeq;
            var (why, reason) = Likely(m, 92);
            // Every freeze goes on the timeline; short ones that keep coming stop popping up each time.
            bool show = Ready("freeze", 60) || st.LastFreezeMs >= 2000;
            return new Alert("freeze", "Game froze", $"{st.LastFreezeMs / 1000:0.0} s without a new frame{why}", Theme.Hot, Quiet: !show) { Why = reason };
        }

        if (sessionAgeMs < 20_000) return null; // let the game finish loading first

        // Outside gameplay only heat matters.
        if (scene)
        {
            if (_cpuHot >= 5 && Ready("cputemp", 180))
                return new Alert("cputemp", "CPU running hot", $"{cpuT:0}° · the limit is {m.CpuLimit:0}° · check the cooler", Theme.Hot);
            if (_gpuHot >= 5 && Ready("gputemp", 180))
                return new Alert("gputemp", "GPU running hot", $"{gpuT:0}° · check fans and airflow", Theme.Hot);
            return null;
        }

        if (_halved >= 8 && Ready("vsync", 900))
            return new Alert("vsync", "V-Sync is halving your FPS",
                $"locked at {half:0} on a {_hz} Hz display · use FreeSync or a frame cap instead", Theme.Warn);
        if (st.SpikePeriodMs > 0 && st.Stutters10s >= 2 && Ready("periodic", 600))
            return new Alert("periodic", "Stutter on a timer",
                $"a hitch every {st.SpikePeriodMs / 1000:0.0} s · close monitoring or RGB software one by one", Theme.Warn);

        if (_vramHigh >= 5 && Ready("vram", 300))
            return new Alert("vram", "Video memory full",
                $"{m.VramUsedMB / 1024:0.0} / {m.VramTotalMB / 1024:0.0} GB · lower texture quality", Theme.Hot);
        if (_cpuHot >= 5 && Ready("cputemp", 180))
            return new Alert("cputemp", "CPU running hot", $"{cpuT:0}° · the limit is {m.CpuLimit:0}° · check the cooler", Theme.Hot);
        if (_gpuHot >= 5 && Ready("gputemp", 180))
            return new Alert("gputemp", "GPU running hot", $"{gpuT:0}° · check fans and airflow", Theme.Hot);
        if (heatEta < 120 && Ready("heatsoon", 300))
            return Forecast(Learner.Heat, 300, new Alert("heatsoon", "CPU heating up", $"{cpuT:0}° now · {cpuHotAt:0}° in about {Math.Max(1, heatEta / 60):0} min · check the cooler", Theme.Warn));
        if (vramEta < 120 && Ready("vramsoon", 300))
            return Forecast(Learner.Vram, 180, new Alert("vramsoon", "Video memory filling up", $"full in about {Math.Max(10, vramEta):0} s · lower texture quality", Theme.Warn));
        // As many as this game always has go on the timeline without popping up.
        bool unusual = st.Stutters10s >= Know.StutterAlarm;
        if (st.Stutters10s >= 3 && st.Stutters10s <= 14 && Ready(unusual ? "stutter" : "stutter as usual", 90))
        {
            // Name the most likely cause when there is one.
            var (why, reason) = Likely(m, 95);
            return new Alert("stutter", "Stutter", $"{st.Stutters10s} frame spikes in 10 s{why}", Theme.Warn, Quiet: !unusual) { Why = reason };
        }
        if (_drop >= 3 && Ready("drop", 120))
        {
            var (why, reason) = Likely(m, 95);
            if (why.Length == 0 && _gpuEma >= 93) (why, reason) = (" · a heavier scene for the graphics card", "Nothing else stood out and the graphics card was fully busy, so the scene itself needs more than before. Lower shadows, effects or resolution scale if it happens often.");
            return new Alert("drop", "FPS drop", $"{st.Current:0} now · {st.Average:0} average{why}", Theme.Warn) { Why = reason };
        }
        // Below the range this game normally stays in; without one, 12% under the usual.
        bool low = Base is { Lo: > 0 } ? session != null && session.AvgFps < Base.Lo : vsUsual <= -12;
        if (low && !float.IsNaN(vsUsual) && !_baselineAlerted && session!.Seconds >= (Base!.Lo > 0 ? 300 : 180))
        {
            _baselineAlerted = true;
            var (why, reason) = Base!.MaxGpu > 0 && gpuT > Base.MaxGpu + 4
                ? ($" · GPU is {gpuT - Base.MaxGpu:0}° hotter than normal", $"The graphics card is {gpuT - Base.MaxGpu:0}° hotter than it normally gets in this game, so it may be slowing down. Dust or a slow fan is the usual reason.")
                : m.HogPct >= 5 ? ($" · {m.HogName} is running in the background", $"{m.HogName} is using {m.HogPct:0}% of the processor while you play. Close it and compare.")
                : Likely(m, 95);
            return new Alert("usual", $"{-vsUsual:0}% below {Base.Word}", Base.Lo > 0 ? $"{session.AvgFps:0} FPS · {Base.Lo:0} to {Base.Hi:0} is normal here{why}" : $"{session.AvgFps:0} vs {Base.Avg:0} FPS{why}", Theme.Warn) { Why = reason };
        }
        if (_hog >= 10 && Ready("hog", 300))
            return new Alert("hog", "Background load", $"{m.HogName} is using {m.HogPct:0}% of the CPU · close it while you play", Theme.Warn);
        if (_ramHigh >= 5 && Ready("ram", 300))
            return new Alert("ram", "Memory nearly full", $"{m.RamUsedGB:0.0} / {m.RamTotalGB:0.0} GB in use · close other programs", Theme.Warn);
        return null;
    }

    /// <summary>
    /// What is most likely behind a stutter, freeze or drop right now: a few words for the pop-up and
    /// the whole reason with the fix. Both empty when nothing stands out.
    /// </summary>
    internal static (string Short, string Why) Likely(Sensors m, float vramFull)
    {
        if (m.CpuThrottle == "thermal") return (" · the processor is overheating", $"The processor had reached its temperature limit ({m.CpuTemp:0}°) and slowed itself down. Clean its cooler and check that the fan is running.");
        if (m.GpuThrottle == "thermal") return (" · the graphics card is overheating", $"The graphics card had reached its temperature limit ({m.GpuTemp:0}°) and slowed itself down. Clean its fans and give the case more air.");
        if (m.VramPct >= vramFull) return (" · video memory is full", $"Video memory was full ({m.VramUsedMB / 1024:0.0} of {m.VramTotalMB / 1024:0.0} GB), so the game had to fetch textures from slower memory. Lower texture quality.");
        if (m.RamPct >= 90) return (" · memory is nearly full", $"The PC's memory was nearly full ({m.RamUsedGB:0.0} of {m.RamTotalGB:0.0} GB), so Windows was moving parts to the disk. Close browsers and other large programs.");
        if (m.HogPct >= 8 && m.HogName.Length > 0) return ($" · {m.HogName} is busy", $"{m.HogName} was using {m.HogPct:0}% of the processor in the background. Close it while you play.");
        if (m.JavaPauseMs >= Detective.JavaMs) return (" · Java was tidying up its memory", $"The game is written in Java, which stopped it for {m.JavaPauseMs} ms to tidy up memory. A little more memory for the game in its launcher makes that rarer; far too much makes each stop longer.");
        if (m.ShaderMs >= Detective.JavaMs) return (" · the game was compiling shaders", $"The game spent {m.ShaderMs} ms of that second compiling shaders, the small programs that draw a surface or an effect. It does so when it meets one for the first time, and again after a new graphics driver or a game update. It gets better as you play.");
        if (m.OtherDiskMBs >= 30) return ($" · {m.OtherDiskName} is using the disk", $"{m.OtherDiskName} was reading or writing {m.OtherDiskMBs:0} MB a second. Let it finish before you play, or pause it.");
        if (Environment.TickCount64 - m.StartedAt < 4000 && m.StartedName.Length > 0) return ($" · {m.StartedName} just started", $"{m.StartedName} started at that moment. Starting a program reads from the disk and takes processor time.");
        if (m.DriverPct >= 40) return (" · a driver held a processor core", $"Drivers took {m.DriverPct}% of one processor core, which nothing else can use meanwhile. Update the network, sound and graphics drivers.");
        if (m.DiskReadMBs >= 8) return (" · loading from the disk", $"The game was reading from the disk ({m.DiskReadMBs:0} MB a second), which is normal when a new area loads. If it happens a lot, move the game to a faster drive.");
        if (m.GameBurst && m.DiskReadMBs >= 1) return (" · a new part of the world was loading", "The game read from the disk and needed far more processor time than usual, as it does when a new area loads. Lower the view distance if it happens a lot.");
        if (m.GameBurst) return (" · the game had a burst of work", $"The game suddenly needed far more processor time than usual ({m.CpuLoad:0}% of the processor was in use). Building new parts of the world does that, as do crowds and explosions. Lower the view distance if it happens a lot.");
        if (m.CpuMaxThread >= 97) return (" · one CPU core is at its limit", "One processor core was fully busy and the game had to wait for it. Lower view distance, crowds or physics, or cap the FPS.");
        return ("", "");
    }

    /// <summary>
    /// Keeps score of a forecast. One that has mostly been wrong in this game only goes on the
    /// timeline; it is still scored there, so it starts popping up again once it is right.
    /// </summary>
    Alert Forecast(string key, int withinSec, Alert alert)
    {
        var score = Forecasts.TryGetValue(key, out var f) ? f : Forecasts[key] = new int[2];
        if (!_open.Any(o => o.key == key)) _open.Add((key, _samples + withinSec));
        bool muted = Know.Forecasts.TryGetValue(key, out var trust) && trust.Muted(score[0], score[1]);
        return muted ? alert with { Quiet = true } : alert;
    }

    bool Ready(string key, int cooldownSec)
    {
        long now = Environment.TickCount64;
        // Each repeat in a session waits twice as long as the one before, up to half an hour.
        var (last, count) = _lastFired.GetValueOrDefault(key);
        if (count > 0 && now - last < Math.Min(Math.Max(1800L, cooldownSec), (long)cooldownSec << Math.Min(count - 1, 10)) * 1000L) return false;
        _lastFired[key] = (now, count + 1);
        return true;
    }

    void BuildInsights(in FrameStats st, Sensors m, Hist? session, float heatEta, float vramEta, float vsUsual)
    {
        Insights.Clear();
        float gpu = _gpuEma;

        if (st.Phase is { Length: > 0 } phase)
        {
            Insights.Add(phase switch
            {
                "cutscene" => $"Cutscene locked at {st.PhaseFps:0} FPS. It is left out of your stats and alerts.",
                "loading" => "Loading screen. Statistics are paused until gameplay resumes.",
                _ => "Menu or pause screen. Statistics are paused until gameplay resumes.",
            });
            if (st.PhaseSec >= 60 && phase == "loading")
                Insights.Add($"This load has taken {st.PhaseSec:0} s. A slow drive or full memory can cause long loads.");
            return;
        }

        if (_halved >= 8)
            Insights.Add($"V-Sync is holding the game at {_hz / 2} FPS, half your {_hz} Hz refresh. FreeSync, triple buffering or a frame cap avoids the halving.");
        if (st.SpikePeriodMs > 0)
            Insights.Add($"Stutters repeat every {st.SpikePeriodMs / 1000:0.0} s, like clockwork. Monitoring, RGB or launcher software polling the hardware is the usual cause.");

        if (m.CpuThrottle == "thermal")
            Insights.Add($"CPU is throttling from heat ({m.CpuTemp:0}°, {m.CpuClockMHz / 1000:0.0} GHz). A better cooler or airflow gives FPS back.");
        else if (m.CpuThrottle == "power")
            Insights.Add($"CPU clocks are dropping under load ({m.CpuClockMHz / 1000:0.0} GHz) without heat. Plug in the charger on a laptop, or look at the power limits in the BIOS.");
        if (m.GpuThrottle == "thermal")
            Insights.Add($"GPU is throttling from heat ({m.GpuTemp:0}°, {m.GpuClockMHz:0} MHz). Check its fans and case airflow.");
        else if (m.GpuThrottle == "power")
            Insights.Add($"GPU clocks fell to {m.GpuClockMHz:0} MHz at full load. A power or driver limit is holding it back, which is normal for many cards.");

        if (m.VramPct >= 92)
            Insights.Add($"Video memory is full ({m.VramUsedMB / 1024:0.0}/{m.VramTotalMB / 1024:0.0} GB). Lower texture quality to stop hitching.");
        else if (vramEta < 180)
            Insights.Add($"Video memory is filling up and will be full in about {Math.Max(10, vramEta):0} s. Lower texture quality before it does.");
        if (m.CpuTemp >= m.CpuHotAt - 2)
            Insights.Add($"CPU at {m.CpuTemp:0}° is close to its {m.CpuLimit:0}° limit. Check the cooler and case airflow.");
        else if (heatEta < 180)
            Insights.Add($"CPU is heating up: about {Math.Max(1, heatEta / 60):0} min to {m.CpuHotAt:0}° at this rate. Check that its fan speeds up.");
        if (m.GpuTemp >= m.GpuHotAt - 1)
            Insights.Add($"GPU at {m.GpuTemp:0}° is running hot. Check its fans and case airflow.");

        if (!float.IsNaN(vsUsual) && Math.Abs(vsUsual) >= 8 && Base != null)
            Insights.Add($"Running {Math.Abs(vsUsual):0}% {(vsUsual < 0 ? "below" : "above")} {Base.Word} in this game ({session!.AvgFps:0} vs {Base.Avg:0} FPS)" +
                (Base.Lo <= 0 ? "." : session.AvgFps < Base.Lo || session.AvgFps > Base.Hi ? $", outside the normal {Base.Lo:0} to {Base.Hi:0}." : ", which is still normal here."));
        if (Know.Fade.Min > 0 && session != null && session.Seconds >= Know.Fade.Min * 60)
            Insights.Add($"FPS usually sags by about {Know.Fade.Loss:0}% after {Learner.Hours(Know.Fade.Min)} in this game. Restarting it may help.");

        if (Tag == GpuBound)
            Insights.Add($"The graphics card is the limit ({gpu:0}% load). Resolution scale and shadows win back the most FPS.");
        else if (Tag == CpuBound)
            Insights.Add($"The GPU has headroom ({gpu:0}% load). You can raise graphics settings without losing FPS.");
        else if (Tag == Capped)
            Insights.Add($"Frame rate is capped near {st.Current:0} FPS with {Math.Max(0, 100 - gpu):0}% GPU headroom to spare.");

        if (session != null && session.Stutters >= 5)
        {
            var clue = Clue();
            Insights.Add(clue.Cause.Length > 0 && clue.Lift > 0
                ? $"Stutters come {clue.Lift:0.#} times as often {Detective.When(clue.Cause)}. {Detective.Advice(clue.Cause, m.JavaAbout)}"
                : clue.Cause.Length > 0 ? $"{session.Stutters} stutters this session, mostly {clue.Cause}. {Detective.Advice(clue.Cause, m.JavaAbout)}".TrimEnd()
                : clue.Unsure.Length > 0 ? $"{session.Stutters} stutters this session with no clear cause. They may come from {clue.Unsure}, which was there nearly all the time. {Detective.Advice(clue.Unsure)}".TrimEnd()
                : clue.Maybe.Length > 0 ? $"{session.Stutters} stutters this session, most of them {Detective.When(clue.Maybe)}. That can still be chance: a longer session will tell."
                : !_detective.Enough ? $"{session.Stutters} stutters so far. Where they come from can be told after five minutes of play and a few more of them."
                : $"{session.Stutters} stutters this session with no clear outside cause, so likely the game itself.");
        }
        if (Tag != Capped && st.Low1 > 0 && st.Average > 0 && st.Low1 < st.Average * 0.55f && st.P5Fps >= 35)
        {
            int cap = (int)(st.P5Fps / 5) * 5;
            Insights.Add($"Uneven pacing: 1% low is {st.Low1 / st.Average * 100:0}% of average. A {cap} FPS cap would feel smoother.");
        }
        if (m.HogPct >= 5 && m.HogName.Length > 0)
            Insights.Add($"{m.HogName} is using {m.HogPct:0}% of the CPU in the background. Close it if you do not need it.");

        if (Insights.Count == 0) Insights.Add("Running clean. No issues detected.");
        if (Insights.Count > 4) Insights.RemoveRange(4, Insights.Count - 4);
    }

    /// <summary>One sentence that sums a finished session up.</summary>
    public static string Debrief(SessionRecord r, Baseline? usual)
    {
        string quality = Quality(r.Smoothness);
        string text = $"{quality} {(r.Kind == "benchmark" ? "run" : "session")} at {r.Avg:0} FPS";
        if (usual != null && usual.Avg > 0 && r.Kind == "session")
        {
            float d = (r.Avg - usual.Avg) / usual.Avg * 100f;
            text += Math.Abs(d) < 3 ? $", in line with {usual.Word}" : $", {Math.Abs(d):0}% {(d > 0 ? "above" : "below")} {usual.Word}";
        }
        if (r.Stutters > 0)
            text += $", {r.Stutters} stutter{(r.Stutters == 1 ? "" : "s")}" +
                    (r.StutterCause.Length == 0 ? "" : r.StutterLift > 0 ? $" ({r.StutterLift:0.#} times as often {Detective.When(r.StutterCause)})" : $" mostly during {r.StutterCause}");
        if (r.Limit == "GPU") text += ". Limited by the graphics card";
        else if (r.Limit == "CPU") text += ". Limited by the CPU or the game engine";
        if (r.ThrottleSeconds >= 10)
            text += $". Throttled for {(r.ThrottleSeconds >= 120 ? r.ThrottleSeconds / 60 + " min" : r.ThrottleSeconds + " s")} ({r.ThrottleWhat})";
        if (r.AvgPing > 0 && (r.AvgPing >= 80 || r.PingLoss >= 2)) // without a single answer nothing is known about it
            text += $". Connection was laggy ({r.AvgPing:0} ms, {r.PingLoss:0}% lost)";
        if (r.Freezes > 0) text += $". Froze {r.Freezes} time{(r.Freezes == 1 ? "" : "s")}";
        var left = new List<string>();
        if (r.Loads > 0) left.Add($"{r.Loads} loading screen{(r.Loads == 1 ? "" : "s")}");
        if (r.Cutscenes > 0) left.Add($"{r.Cutscenes} cutscene{(r.Cutscenes == 1 ? "" : "s")}");
        if (r.MenuSeconds >= 30) left.Add("menus");
        if (left.Count > 0) text += $". {string.Join(", ", left)} left out of the numbers";
        return text + ".";
    }
}

/// <param name="Id">Its entry in the <see cref="Guide"/> when it is not all right.</param>
public sealed record Check(bool Ok, string Text, string Id = "");

/// <summary>
/// Explains a finished session in plain language: what went well, what went
/// wrong, and what most likely caused it. Level: 0 good, 1 worth knowing, 2 cost you frames.
/// </summary>
static class SessionReport
{
    public static List<(string text, int level)> Explain(SessionRecord r)
    {
        var why = new List<(string, int)>();

        if (r.CutShort)
            why.Add(($"This session was cut short: the PC or NotchHUD stopped while the game was running. The numbers cover it up to the last minute before that.{(r.CutReason.Length > 0 ? $" Reason: {r.CutReason}." : "")}{(r.CutFix.Length > 0 ? " " + r.CutFix : "")}", 2));

        why.AddRange(Learner.Compare(r)); // with earlier sessions of the same game

        if (r.ThrottleSeconds >= 10)
        {
            string len = r.ThrottleSeconds >= 120 ? $"{r.ThrottleSeconds / 60} min" : $"{r.ThrottleSeconds} s";
            string fix = r.ThrottleWhat.StartsWith("CPU") ? "Clean the CPU cooler, check its mounting and case airflow."
                : r.ThrottleWhat.Contains("power") ? "Check the GPU power limit in the driver software."
                : "Clean the GPU fans and give the case more airflow.";
            why.Add(($"Hardware throttled for {len} ({r.ThrottleWhat}), lowering clocks and FPS. {fix}", 2));
        }

        if (r.MaxCpuTemp >= 90) why.Add(($"CPU peaked at {r.MaxCpuTemp:0}°, at its limit. Clean its cooler and check that it is seated firmly.", 2));
        else if (r.MaxCpuTemp >= 82) why.Add(($"CPU peaked at {r.MaxCpuTemp:0}°, warm but within limits.", 1));
        if (r.MaxGpuTemp >= 85) why.Add(($"GPU peaked at {r.MaxGpuTemp:0}°, hot enough to slow down. Clean its fans and give the case more air, or cap the FPS.", 2));
        else if (r.MaxGpuTemp >= 78) why.Add(($"GPU peaked at {r.MaxGpuTemp:0}°, warm but within limits.", 1));

        if (r.Stutters > 0)
        {
            float perMin = r.Seconds > 0 ? r.Stutters / (r.Seconds / 60f) : 0;
            int lvl = r.Stutters == 1 ? 0 : perMin >= 1 ? 2 : perMin >= 0.2f ? 1 : 0;
            why.Add((r.Stutters == 1 ? "One stutter in the whole session, nothing to worry about."
                : r.StutterCause.Length > 0 && r.StutterLift > 0
                ? $"{r.Stutters} stutters. They come {r.StutterLift:0.#} times as often {Detective.When(r.StutterCause)}, which accounts for about {r.StutterShare}% of them. {Detective.Advice(r.StutterCause, r.Java)}".TrimEnd()
                    + (r.StutterAlso.Length > 0 ? $" Another {r.StutterAlsoShare}% come {Detective.When(r.StutterAlso)}. {Detective.Advice(r.StutterAlso, r.Java)}".TrimEnd() : "")
                : r.StutterCause.Length > 0 ? $"{r.Stutters} stutters, mostly during {r.StutterCause}. {Detective.Advice(r.StutterCause, r.Java)}".TrimEnd()
                : r.StutterUnsure.Length > 0 ? $"{r.Stutters} stutters. No clear cause stood out. They may come from {r.StutterUnsure}, which was there nearly the whole session. {Detective.Advice(r.StutterUnsure)}".TrimEnd()
                : r.StutterMaybe.Length > 0 ? $"{r.Stutters} stutters, most of them {Detective.When(r.StutterMaybe)}. The session was too short to rule out chance."
                : $"{r.Stutters} stutters with no outside cause found, so most likely the game itself: preparing shaders or loading areas. That gets better when you play the same places again.", lvl));
        }
        else why.Add(("No stutters.", 0));

        if (r.Avg > 0 && r.Low1 > 0)
        {
            float ratio = r.Low1 / r.Avg;
            why.Add(ratio < 0.5f
                ? ($"Uneven frame pacing: the 1% low ({r.Low1:0}) is only {ratio * 100:0}% of the average. A frame cap near {Math.Max(30, (int)((r.Held95 > 0 ? r.Held95 : r.Low1 * 1.2f) / 5) * 5)} would feel smoother.", 1)
                : ($"Even frame pacing: the 1% low is {ratio * 100:0}% of the average.", 0));
        }

        if (r.Limit == "GPU") why.Add(("The graphics card set the frame rate most of the time. Lower resolution scale or shadows for more FPS.", 0));
        else if (r.Limit == "CPU") why.Add(("The CPU or the game engine set the frame rate, with GPU power to spare. Graphics settings can go up for free.", 0));
        else if (r.Limit == "Cap") why.Add(("The frame rate sat at a cap (V-Sync or a limiter) most of the time.", 0));

        if (r.AvgPing > 0)
        {
            int lvl = r.PingLoss >= 2 || r.AvgPing >= 100 ? 2 : r.AvgPing >= 60 || r.MaxPing >= 200 ? 1 : 0;
            why.Add(($"Connection: {r.AvgPing:0} ms average, {r.MaxPing:0} ms worst, {r.PingLoss:0.#}% of pings lost.{(lvl == 0 ? "" : " Use a network cable and pause downloads; the timeline says whether the router or the internet was at fault.")}", lvl));
        }

        if (r.Freezes > 0)
            why.Add(($"The game froze {r.Freezes} time{(r.Freezes == 1 ? "" : "s")} (over a second without a frame). {FreezeCause(r)}", 2));
        if (r.Events.Any(e => e.Contains("V-Sync is halving")))
            why.Add(("V-Sync halved the frame rate at times. FreeSync or a frame cap just under the refresh rate avoids that.", 1));
        if (r.Events.Any(e => e.Contains("Stutter on a timer")))
            why.Add(("Stutters came on a regular timer, a sign of background software polling the hardware rather than the game.", 1));

        var left = new List<string>();
        static string Len(int s) => s >= 120 ? $"{s / 60} min" : $"{s} s";
        if (r.Loads > 0) left.Add($"{r.Loads} loading screen{(r.Loads == 1 ? "" : "s")} ({Len(r.LoadingSeconds)})");
        if (r.Cutscenes > 0) left.Add($"{r.Cutscenes} cutscene{(r.Cutscenes == 1 ? "" : "s")} ({Len(r.CutsceneSeconds)})");
        if (r.MenuSeconds >= 10) left.Add($"menus ({Len(r.MenuSeconds)})");
        if (left.Count > 0)
            why.Add(($"Left out of the numbers so they show real gameplay only: {string.Join(", ", left)}.", 0));
        if (r.Loads > 0 && r.LoadingSeconds / r.Loads >= 40)
            why.Add(($"Loading screens averaged {r.LoadingSeconds / r.Loads} s. Installing the game on the NVMe drive shortens them.", 1));

        int winSerious = r.Events.Count(e => e.Contains("Windows:") && (e.Contains("Hardware error (") || e.Contains("Graphics card stopped answering") || e.Contains("Blue screen")
                                              || e.Contains("Disk error") || e.Contains("Graphics driver crashed")));
        if (winSerious > 0)
        {
            string id = r.Events.Any(e => e.Contains("Windows: Graphics driver crashed") || e.Contains("Windows: Graphics card stopped answering")) ? "win-gpu-crash" : r.Events.Any(e => e.Contains("Windows: Disk error")) ? "win-disk"
                : r.Events.Any(e => e.Contains("Windows: Hardware error")) ? "win-whea" : "win-bsod";
            why.Add(($"Windows logged {winSerious} serious error{(winSerious == 1 ? "" : "s")} during the session; see the timeline. {Guide.First(id)}", 2));
        }
        if (r.Events.Any(e => e.Contains("Windows:") && e.Contains(r.Game + " crashed", StringComparison.OrdinalIgnoreCase)
                              || e.Contains("Windows:") && e.Contains(r.Exe + " crashed", StringComparison.OrdinalIgnoreCase)))
        {
            // The timeline line ends with the reason: "Windows: Game crashed · in the AMD graphics driver".
            string line = r.Events.Last(e => e.Contains("Windows:") && e.Contains(" crashed", StringComparison.OrdinalIgnoreCase));
            int dot = line.IndexOf(" · ", StringComparison.Ordinal);
            string reason = dot > 0 && !line.Contains("faulting module") ? $": {line[(dot + 3)..]}" : "";
            why.Add(($"The game crashed at the end of this session{reason}. {Guide.First("game-crash")} Update the graphics driver if it happens again.", 2));
        }

        return why.OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>What the timeline says was going on when the game froze.</summary>
    static string FreezeCause(SessionRecord r)
    {
        var reasons = r.Events.Where(e => e.Contains("  Game froze · ")).Select(e => e.Split(" · ")).Where(p => p.Length > 2).Select(p => p[2].Trim()).ToList();
        if (reasons.Count == 0) return "Nothing on the PC stood out at those moments. " + "If it goes on, move the game to an SSD and let the launcher verify its files.";
        var top = reasons.GroupBy(x => x).MaxBy(g => g.Count())!;
        string fix = top.Key.Contains("video memory") ? "Lower texture quality." : top.Key.Contains("memory") ? "Close other programs."
            : top.Key.Contains("disk") ? "A faster drive helps." : top.Key.Contains("overheating") ? "Check coolers and airflow."
            : top.Key.Contains("busy") ? "Close it while you play." : top.Key.Contains("core") ? "Lower view distance or cap the FPS." : "";
        return $"What was going on{(top.Count() > 1 ? ", most often" : "")}: {top.Key}. {fix}".TrimEnd();
    }
}

/// <summary>
/// Pre-flight: a quick look over the system the moment a game starts, so
/// problems show up before they cost frames.
/// </summary>
static class Preflight
{
    static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        { "Idle", "System", "Memory Compression", "Registry", "NotchHUD", "MsMpEng", "dwm", "explorer", "vmmem" };

    /// <summary>Dedicated video memory the game itself holds, from the Windows GPU counters.</summary>
    static float GameVramMB(int pid)
    {
        var category = new PerformanceCounterCategory("GPU Process Memory");
        string key = $"pid_{pid}_";
        double bytes = 0;
        foreach (string name in category.GetInstanceNames())
        {
            if (!name.StartsWith(key, StringComparison.OrdinalIgnoreCase)) continue;
            using var counter = new PerformanceCounter("GPU Process Memory", "Dedicated Usage", name, true);
            bytes += counter.RawValue;
        }
        return (float)(bytes / 1048576.0);
    }

    public static List<Check> Run(Sensors m, int gamePid, string key, string game, int optimized = -1, GameAdvice? advice = null)
    {
        var list = new List<Check>();
        if (optimized > 0)
            list.Add(new Check(true, $"Optimizer engaged: {optimized} background processes in efficiency mode"));
        else if (optimized == 0)
            list.Add(new Check(true, "Optimizer engaged: nothing in the background needed calming"));

        // Video memory held by everything except the game.
        float idleVramMB = float.NaN;
        try { idleVramMB = Math.Max(0, m.VramUsedMB - GameVramMB(gamePid)); }
        catch (Exception ex) { Log.Write("pre-flight: video memory counter unavailable: " + ex.Message); }

        // Display refresh rate against what the panel can do at this resolution.
        try
        {
            var (hz, maxHz) = DisplayRefresh();
            if (hz > 0)
                list.Add(maxHz > hz + 1
                    ? new Check(false, $"Display is running at {hz} Hz but supports {maxHz} Hz. Change it in Windows display settings", "pre-hz")
                    : new Check(true, $"Display at {hz} Hz"));
        }
        catch { }

        float free = m.RamTotalGB - m.RamUsedGB;
        if (m.RamTotalGB > 0)
            list.Add(free / m.RamTotalGB < 0.25f
                ? new Check(false, $"Only {free:0.0} GB of system memory is free. Close other programs", "pre-ram")
                : new Check(true, $"{free:0} GB of system memory free"));

        if (!float.IsNaN(idleVramMB) && m.VramTotalMB > 0)
            list.Add(idleVramMB / m.VramTotalMB >= 0.25f
                ? new Check(false, $"Other apps already hold {idleVramMB / 1024:0.0} GB of video memory. Close browsers and other games", "pre-vram")
                : new Check(true, "Video memory is clear"));

        // Heaviest background program by memory, all of its processes together.
        try
        {
            var byName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Processes.All())
                if (p.Pid != gamePid && !Ignored.Contains(p.Name))
                    byName[p.Name] = byName.GetValueOrDefault(p.Name) + p.WorkingSet;
            if (byName.Count > 0)
            {
                var top = byName.MaxBy(kv => kv.Value);
                double gb = top.Value / 1073741824.0;
                list.Add(gb >= 2
                    ? new Check(false, $"{top.Key} is holding {gb:0.0} GB of memory in the background. Close it if you do not need it", "pre-apps")
                    : new Check(true, "Background apps are light"));
            }
        }
        catch { }

        float cpu = m.CpuTemp, gpu = m.GpuTemp;
        if (!float.IsNaN(cpu))
            list.Add(cpu >= m.CpuHotAt - 10
                ? new Check(false, $"CPU is already at {cpu:0}° before the game has warmed up. Check the cooler", "pre-heat")
                : new Check(true, float.IsNaN(gpu) ? $"Temperatures normal (CPU {cpu:0}°)" : $"Temperatures normal (CPU {cpu:0}°, GPU {gpu:0}°)"));

        if (advice is { Measured: true, Level: > 0 } && advice.Todo.FirstOrDefault() is { } best)
            list.Add(new Check(false, $"Game settings: {best.Name} {best.Want} instead of {best.Now} would help" + (advice.Todo.Count() is > 1 and var n ? $", and {n - 1} more" : "") + ". See Games and settings", "pre-settings"));
        list.AddRange(Learner.Preflight(key, game));
        return list;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool EnumDisplaySettingsW(string? device, int mode, IntPtr devMode);

    /// <summary>Current and highest refresh rate of the primary display at its current resolution.</summary>
    public static (int hz, int maxHz) DisplayRefresh()
    {
        const int Size = 220, OffSize = 68, OffWidth = 172, OffHeight = 176, OffHz = 184;
        IntPtr mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(Size);
        try
        {
            void Clear()
            {
                for (int i = 0; i < Size; i += 4) System.Runtime.InteropServices.Marshal.WriteInt32(mem, i, 0);
                System.Runtime.InteropServices.Marshal.WriteInt16(mem, OffSize, Size);
            }
            int Read(int off) => System.Runtime.InteropServices.Marshal.ReadInt32(mem, off);

            Clear();
            if (!EnumDisplaySettingsW(null, -1, mem)) return (0, 0);
            int w = Read(OffWidth), h = Read(OffHeight), hz = Read(OffHz), max = hz;
            for (int i = 0; i < 2000; i++)
            {
                Clear();
                if (!EnumDisplaySettingsW(null, i, mem)) break;
                if (Read(OffWidth) == w && Read(OffHeight) == h) max = Math.Max(max, Read(OffHz));
            }
            return (hz, max);
        }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
    }
}

/// <summary>Optional spoken alerts through the Windows speech engine.</summary>
static class Voice
{
    static dynamic? _voice;
    static bool _failed, _translate;
    static string _spokenFor = "";

    /// <summary>Takes a voice that speaks the language. False when Windows has none.</summary>
    static bool Pick(int language)
    {
        dynamic voices = _voice!.GetVoices(language == 0 ? "Language=409" : $"Language={language:X}", "");
        if (voices.Count == 0) return false;
        _voice!.Voice = voices.Item(0);
        return language != 0;
    }

    public static void Say(string text)
    {
        if (_failed) return;
        try
        {
            if (_voice == null)
            {
                Type? t = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (t == null) throw new InvalidOperationException("Windows has no speech engine");
                _voice = Activator.CreateInstance(t);
            }
            // In the language of the app when Windows has a voice for it, else in English.
            if (_spokenFor != L.Code) { _spokenFor = L.Code; _translate = Pick(L.Speech); }
            _voice!.Speak((_translate ? L.T(text) : text).Replace("·", ","), 1 | 2); // asynchronous, cancel anything still speaking
        }
        catch (Exception ex)
        {
            _failed = true;
            Problems.Going("own-voice", "Alerts are not read out loud: " + ex.Message.TrimEnd('.'), 1, tell: true);
        }
    }
}
