using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace NotchHUD;

public struct FrameStats
{
    public float Current;      // FPS over the last second
    public float Average;      // FPS over the rolling window
    public float Low1;         // average of the slowest 1% of frames, as FPS
    public float Low01;        // average of the slowest 0.1% of frames, as FPS
    public float MedianMs;     // median frame time in the rolling window
    public float P5Fps;        // FPS that 95% of frames beat
    public float Jitter;       // frame-time variation over the last second (std / mean)
    public int Stutters10s;    // frame-time spikes in the last 10 seconds
    public int FramesLastSec;
    public float WorstMs;      // slowest frame of the last second or a little more
    public int SpikeSeq;       // goes up with every stutter the moment it is over; the counts in Hist follow a second later
    public int Samples;
    public long AgeMs;         // time since the last present was seen

    // What kind of scene is on screen. Frames outside gameplay are left out of every statistic.
    public string Phase;       // null/"" gameplay, "loading", "cutscene", "menu"
    public float PhaseSec;     // how long the current non-gameplay phase has lasted
    public float PhaseFps;     // frame rate during it (the cutscene's cap, for example)
    public int FreezeSeq;      // goes up by one with every freeze (a pause in gameplay without a frame)
    public float LastFreezeMs; // length of the latest freeze
    public float SpikePeriodMs; // > 0 when recent stutters repeat on a regular timer
    public double ShaderMs;     // time spent compiling shaders since the game was first seen (Direct3D 12 only)
}

/// <summary>Frame-time histogram: whole-session statistics in a few kilobytes.</summary>
public sealed class Hist
{
    const int N = 4096;
    const float PerMs = 20f; // 0.05 ms buckets, up to ~205 ms
    const int Long = 2048;   // then buckets of 1 ms, up to ~2.2 s: a few long stutters decide the lows
    readonly int[] _b = new int[N + Long];

    static int Bucket(float ft)
    {
        float i = ft * PerMs;
        return i < N ? (int)Math.Max(0, i) : (int)Math.Min(N + Long - 1, N + (ft - N / PerMs));
    }

    double Ms(int i) => i < N ? (i + 0.5) / PerMs : i < N + Long - 1 ? N / PerMs + i - N + 0.5 : Math.Max(MaxMs, N / PerMs + Long);

    public long Count;
    public double SumMs;
    public float MaxMs;
    public int Stutters;

    // Time left out of the statistics, and how often it happened.
    public double LoadingMs, CutsceneMs, MenuMs;
    public int Loads, Cutscenes, Freezes;

    public void Add(float ft, int stutters)
    {
        _b[Bucket(ft)]++;
        Count++;
        SumMs += ft;
        if (ft > MaxMs) MaxMs = ft;
        Stutters += stutters;
    }

    public Hist Clone()
    {
        var h = new Hist
        {
            Count = Count, SumMs = SumMs, MaxMs = MaxMs, Stutters = Stutters,
            LoadingMs = LoadingMs, CutsceneMs = CutsceneMs, MenuMs = MenuMs,
            Loads = Loads, Cutscenes = Cutscenes, Freezes = Freezes,
        };
        Array.Copy(_b, h._b, _b.Length);
        return h;
    }

    public double Seconds => SumMs / 1000.0;
    public float AvgFps => Count > 0 && SumMs > 0 ? (float)(Count * 1000.0 / SumMs) : 0;

    /// <summary>The frame rate reached or beaten for this share of the time. A cap there would be held that often.</summary>
    public float FpsHeld(double share)
    {
        if (Count == 0 || SumMs <= 0) return 0;
        double enough = SumMs * share, sum = 0;
        for (int i = 0; i < _b.Length; i++)
        {
            double ms = Ms(i);
            sum += _b[i] * ms;
            if (sum >= enough) return (float)(1000 / ms);
        }
        return (float)(1000 / Ms(_b.Length - 1));
    }

    /// <summary>Average of the slowest fraction of frames, as FPS.</summary>
    public float LowFps(double fraction)
    {
        if (Count == 0) return 0;
        long k = Math.Max(1, (long)Math.Ceiling(Count * fraction)), left = k;
        double sum = 0;
        for (int i = _b.Length - 1; i >= 0 && left > 0; i--)
        {
            long take = Math.Min(left, _b[i]);
            if (take == 0) continue;
            sum += take * Ms(i);
            left -= take;
        }
        return sum > 0 ? (float)(k * 1000.0 / sum) : 0;
    }
}

/// <summary>
/// Measures frame times without touching the game: listens to the Windows
/// present events (DXGI, Direct3D 9, and the graphics kernel as a fallback
/// for OpenGL/Vulkan) over ETW, the same source PresentMon uses.
/// </summary>
public sealed class FrameTracker : IDisposable
{
    static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    static readonly Guid D3D12 = new("5D8087DD-3A9B-4F56-90DF-49196CDC4F11");

#if TESTS
    static readonly string SessionName = "NotchHUD-Test-" + TestRunner.Suite; // two traces of one name would stop each other
#else
    const string SessionName = "NotchHUD-Presents";
#endif
    const int DxgiPresentStart = 42;
    const int D3D9PresentStart = 1;
    const int DxgKrnlPresent = 184;
    const ulong DxgKrnlPresentKeyword = 0x8000000;
    // Only the making of pipelines has this keyword, which is when the driver compiles shaders. Drawing does not have it.
    const ulong D3D12TimingKeyword = 0x2000000000000000;
    const int D3D12FirstCompile = 155, D3D12LastCompile = 160; // pipeline, ray tracing pipeline, addition to one: start and stop of each

    // Frames kept per process: a few seconds for anything that happens to draw,
    // the whole statistics window once a session measures it.
    const int SmallCap = 1 << 11, FullCap = 1 << 15;
    public const double WindowMs = 120_000; // rolling stats window

    sealed class Proc
    {
        public int Cap = SmallCap;
        public double[]? Ts;
        public float[]? Ft;
        public long Count;
        public bool HasLast;
        public bool Skip;      // the trace was started again: the time since the last frame says nothing
        public double LastTs;
        public double LastRuntimeTs = double.NegativeInfinity;
        public double ResetTs = double.NegativeInfinity;
        public long LastTick;
        public float Ema;
        public int Pending;
        public long MuteUntil;
        public readonly double[] SpikeTs = new double[32];
        public int SpikeIdx;
        public Hist? Session, Bench;
        public bool Pinned;

        // Scene classification. Frames wait in half-second windows (Cur, then B,
        // then A) for about a second before they count, so when a cutscene or
        // loading screen is recognised its first frames, and the hitch going
        // into it, can still be left out.
        public byte[]? Ph;                      // per ring slot: 0 gameplay, else left out
        public List<Frame> A = new(), B = new(), Cur = new();
        public double WinStartTs;
        public string Phase = "", RawPhase = "";
        public int RawStreak, Grace, FreezeSeq;
        public double PhaseStartTs, PhaseFps, BaseFps, GapMs, GapStartTs;
        public float LastFreezeMs;

        // Compiling shaders: when each thread began, since when at least one does, and how long that was in all.
        public Dictionary<int, double>? Compiling;
        public double CompileFrom, CompiledMs;

        public void Compile(int thread, bool start, double ts)
        {
            if (start)
            {
                Compiling ??= new();
                if (Compiling.Count == 0) CompileFrom = ts;
                else if (ts - CompileFrom > 60_000) { Compiling.Clear(); CompileFrom = ts; } // an end was lost
                Compiling[thread] = ts;
            }
            else if (Compiling != null && Compiling.Remove(thread) && Compiling.Count == 0) CompiledMs += Math.Max(0, ts - CompileFrom);
        }

        /// <summary>Makes room for the full window, keeping the frames already there in place.</summary>
        public void Grow()
        {
            if (Cap == FullCap) return;
            if (Ts != null)
            {
                var ts = new double[FullCap];
                var ft = new float[FullCap];
                var ph = new byte[FullCap];
                for (long k = Math.Max(0, Count - Cap); k < Count; k++)
                {
                    int from = (int)(k & (Cap - 1)), to = (int)(k & (FullCap - 1));
                    ts[to] = Ts[from]; ft[to] = Ft![from]; ph[to] = Ph![from];
                }
                (Ts, Ft, Ph) = (ts, ft, ph);
            }
            Cap = FullCap;
        }
    }

    /// <param name="Idx">Running number of the frame in its process (its ring slot is Idx modulo the ring size).</param>
    public readonly record struct Frame(float Ft, int Stutters, long Idx, double Ts);

    /// <summary>Latest GPU load, fed in from the sensors; helps tell a cutscene or menu from a heavy scene.</summary>
    public volatile float GpuLoadHint = float.NaN;

    readonly object _gate = new();
    readonly Dictionary<int, Proc> _procs = new();
    TraceEventSession? _session;
    Thread? _thread;
    System.Threading.Timer? _flush;
    long _lastPrune;

    public long EventsSeen;
    public string? Error { get; private set; }

    double _tsBase;           // a trace started again counts from zero; added so time never runs backwards
    long _firstStart;
    volatile bool _closing;
    volatile Exception? _failure;
    volatile bool _down;      // the trace is not running and should be
    long _downSince, _seenAtStart;
    int _tries;

    /// <summary>Call once a second: starts the trace again when it failed or was stopped, waiting longer each time.</summary>
    public void Watch()
    {
        if (!_down)
        {
            // Frames arriving is the proof that it works.
            if (_tries > 0 && Interlocked.Read(ref EventsSeen) > _seenAtStart + 100) { _tries = 0; Error = null; Problems.Over("own-fps"); }
            return;
        }
        if (_downSince == 0)
        {
            _downSince = Environment.TickCount64;
            var why = Explain.Tracing(_failure);
            // Stopped once and running again five seconds later is not worth a pop-up.
            Problems.Going("own-fps", "FPS cannot be measured: " + why.Short, 2, why.Why, why.Fix, tell: _failure != null || _tries > 0);
            return;
        }
        int wait = _tries switch { 0 => 5, 1 => 30, 2 => 120, _ => 600 };
        if (Environment.TickCount64 - _downSince < wait * 1000L) return;
        _tries++;
        Log.Write($"frame trace: starting again, try {_tries}");
        Restart();
    }

    /// <summary>Ends the trace and starts a new one. Statistics gathered so far are kept.</summary>
    public void Restart()
    {
        var old = _session;
        _session = null;
        try { old?.Dispose(); } catch { }
        lock (_gate)
            foreach (var p in _procs.Values) { (p.Skip, p.Pending) = (true, 0); p.Compiling?.Clear(); }
        Start();
    }

    public void Start()
    {
        _down = false;
        _downSince = 0;
        _failure = null;
        _seenAtStart = Interlocked.Read(ref EventsSeen);
        if (_firstStart == 0) _firstStart = System.Diagnostics.Stopwatch.GetTimestamp();
        else _tsBase = System.Diagnostics.Stopwatch.GetElapsedTime(_firstStart).TotalMilliseconds;
        try
        {
            var session = _session = new TraceEventSession(SessionName) { StopOnDispose = true, BufferSizeMB = 16 };
            _session.EnableProvider(Dxgi, TraceEventLevel.Informational, 0,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { DxgiPresentStart } });
            _session.EnableProvider(D3D9, TraceEventLevel.Informational, 0,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { D3D9PresentStart } });
            _session.EnableProvider(DxgKrnl, TraceEventLevel.Informational, DxgKrnlPresentKeyword,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { DxgKrnlPresent } });
            // An extra: without it only the reason "compiling shaders" is missing.
            try
            {
                _session.EnableProvider(D3D12, TraceEventLevel.Informational, D3D12TimingKeyword,
                    new TraceEventProviderOptions { EventIDsToEnable = Enumerable.Range(D3D12FirstCompile, D3D12LastCompile - D3D12FirstCompile + 1).ToList() });
            }
            catch (Exception ex) { Log.Write("shader events: " + ex.Message); }

            _session.Source.AllEvents += OnEvent;
            _thread = new Thread(() =>
            {
                Exception? end = null;
                try { session.Source.Process(); }
                // Mostly Processing just returns when somebody ends the trace; now and then it says that the trace is unknown.
                catch (Exception ex) when (Explain.TraceGone(ex)) { }
                catch (Exception ex) { end = ex; Log.Write("ETW loop failed: " + ex); }
                if (_closing || _session != session) return; // ended on purpose
                // Processing also just returns when another program stops the trace.
                Error = end?.Message ?? "the trace was stopped";
                _failure = end;
                _down = true;
            })
            { IsBackground = true, Name = "etw", Priority = ThreadPriority.BelowNormal };
            _thread.Start();

            // Windows holds real-time events back until a buffer fills; flushing
            // keeps the readout live. See Live for how often.
            _flush ??= new System.Threading.Timer(_ => FlushSession(), null, 1000, 1000);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            if (_tries == 0) Log.Write("ETW start failed: " + ex);
            _failure = ex;
            _down = true;
        }
    }

    void OnEvent(TraceEvent e)
    {
        int id = (int)e.ID;
        Guid g = e.ProviderGuid;
        bool runtime;
        if (g == Dxgi)
        {
            if (id != DxgiPresentStart) return;
            // Payload: swap chain pointer, flags, sync interval. Skip DXGI_PRESENT_TEST.
            int off = e.PointerSize;
            if (e.EventDataLength >= off + 4 && (Marshal.ReadInt32(e.DataStart, off) & 0x1) != 0) return;
            runtime = true;
        }
        else if (g == D3D9)
        {
            if (id != D3D9PresentStart) return;
            runtime = true;
        }
        else if (g == DxgKrnl)
        {
            if (id != DxgKrnlPresent) return;
            runtime = false;
        }
        else if (g == D3D12)
        {
            if (id is >= D3D12FirstCompile and <= D3D12LastCompile) Compile(e.ProcessID, e.ThreadID, (id - D3D12FirstCompile) % 2 == 0, _tsBase + e.TimeStampRelativeMSec);
            return;
        }
        else return;

        int pid = e.ProcessID;
        if (pid <= 4) return;
        Present(pid, _tsBase + e.TimeStampRelativeMSec, Environment.TickCount64, runtime);
    }

    /// <summary>A thread of a process begins or ends compiling shaders.</summary>
    internal void Compile(int pid, int thread, bool start, double ts)
    {
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p))
            {
                _procs[pid] = p = new Proc { LastTick = Environment.TickCount64 };
            }
            p.Compile(thread, start, ts);
        }
    }

    /// <summary>One present from a process. Separate from the ETW callback so it can be fed directly in tests.</summary>
    internal void Present(int pid, double ts, long tick, bool runtime)
    {
        lock (_gate)
        {
            EventsSeen++;
            if (!_procs.TryGetValue(pid, out var p)) { p = new Proc(); _procs[pid] = p; }

            // Kernel presents are only used for processes with no DXGI/D3D9 events
            // (OpenGL, Vulkan), otherwise every frame would be counted twice.
            if (runtime) p.LastRuntimeTs = ts;
            else if (ts - p.LastRuntimeTs < 2000) return;

            double delta = ts - p.LastTs;
            bool hadLast = p.HasLast && !p.Skip;
            p.Skip = false;
            p.LastTs = ts;
            p.LastTick = tick;
            p.HasLast = true;

            // Gaps over a second are pauses, loading or alt-tab, not frames. The
            // next classification decides which: a freeze or a loading screen.
            if (hadLast && delta > 1000 && tick >= p.MuteUntil)
            {
                p.GapMs = delta;
                p.GapStartTs = ts - delta;
            }

            if (hadLast && delta > 0 && delta <= 1000 && tick >= p.MuteUntil)
            {
                float ft = (float)delta;
                p.Ts ??= new double[p.Cap];
                p.Ft ??= new float[p.Cap];
                p.Ph ??= new byte[p.Cap];
                int i = (int)(p.Count & (p.Cap - 1));
                p.Ts[i] = ts;
                p.Ft[i] = ft;
                p.Ph[i] = 0;
                p.Count++;

                // A stutter is one or two frames far slower than the recent pace.
                // Three in a row means the pace itself changed (menu, cutscene,
                // frame cap), which is not a stutter.
                bool spiky = p.Ema > 0 && ft > p.Ema * 2.5f && ft > p.Ema + 12f;
                int stutters = 0;
                if (spiky)
                {
                    if (++p.Pending >= 3) { p.Pending = 0; p.Ema = ft; }
                }
                else
                {
                    stutters = p.Pending;
                    p.Pending = 0;
                    // Hitches in a loading screen or cutscene are not stutters in the game.
                    if (p.Phase.Length == 0)
                        for (int k = 0; k < stutters; k++) p.SpikeTs[p.SpikeIdx++ & 31] = ts;
                    p.Ema = p.Ema <= 0 ? ft : p.Ema + (ft - p.Ema) * 0.05f;
                }

                // Frames reach the statistics through the classification windows.
                p.Cur.Add(new Frame(ft, stutters, p.Count - 1, ts));
                if (p.WinStartTs <= 0) p.WinStartTs = ts;
                if (ts - p.WinStartTs >= 500) Classify(p, ts);
            }

            if (tick - _lastPrune > 10_000)
            {
                _lastPrune = tick;
                List<int>? dead = null;
                foreach (var kv in _procs)
                    if (!kv.Value.Pinned && tick - kv.Value.LastTick > 30_000) (dead ??= new()).Add(kv.Key);
                if (dead != null) foreach (int d in dead) _procs.Remove(d);
            }
        }
    }

    // ------------------------------------------------- scene classification

    // Frame rates games lock cutscenes and videos to.
    static readonly float[] SceneCaps = { 24, 25, 30, 48, 50, 60 };

    static float NearCap(double fps)
    {
        foreach (float cap in SceneCaps)
            if (Math.Abs(fps - cap) <= cap * 0.04) return cap;
        return 0;
    }

    static byte Code(string phase) => phase switch { "loading" => 1, "cutscene" => 2, "menu" => 3, _ => 4 };

    /// <summary>
    /// Runs every half second of frames: decides what the last window was,
    /// applies hysteresis, and either releases the oldest waiting window into
    /// the statistics or leaves the windows out. Called under the lock.
    /// </summary>
    void Classify(Proc p, double ts)
    {
        var w = p.Cur;
        int n = w.Count, longN = 0;
        double sum = 0, sq = 0;
        foreach (var f in w)
        {
            sum += f.Ft;
            sq += (double)f.Ft * f.Ft;
            if (f.Ft > 50) longN++;
        }
        double mean = sum / n, fps = 1000.0 / mean;
        double cv = n > 2 ? Math.Sqrt(Math.Max(0, sq / n - mean * mean)) / mean : 0;
        float gpu = GpuLoadHint;
        bool knowBase = p.BaseFps > 0;

        string raw = "";
        // Loading: a crawl, or mostly long frames, far below the normal pace.
        if ((fps < 12 || (longN >= n * 0.25 && fps < 25)) && (!knowBase || fps < p.BaseFps * 0.5))
            raw = "loading";
        // Cutscene or video: locked hard to a standard rate well under the normal
        // pace, without the GPU being maxed (that would be a heavy scene under V-Sync).
        else if (n >= 8 && cv < 0.06 && NearCap(fps) is float cap and > 0 && knowBase && p.BaseFps > cap * 1.35 && !(gpu >= 90))
            raw = "cutscene";
        // Menu: running far faster than normal with the GPU mostly idle.
        else if (knowBase && fps > Math.Max(p.BaseFps * 1.8, 150) && !float.IsNaN(gpu) && gpu < 60)
            raw = "menu";

        // A pause in presenting just before this window: a short one in the
        // middle of gameplay is a freeze, anything else is loading.
        bool forced = false;
        if (p.GapMs > 0)
        {
            if (raw.Length == 0 && p.Phase.Length == 0 && p.GapMs < 5000)
            {
                p.FreezeSeq++;
                p.LastFreezeMs = (float)p.GapMs;
                if (p.Session != null) p.Session.Freezes++;
                if (p.Bench != null) p.Bench.Freezes++;
            }
            else if (p.Phase != "loading")
            {
                raw = "loading";
                forced = true;
            }
            p.GapMs = 0;
        }

        if (raw == p.RawPhase) p.RawStreak++;
        else { p.RawPhase = raw; p.RawStreak = 1; }
        string phase = forced || p.RawStreak >= 2 ? p.RawPhase : p.Phase;

        if (phase != p.Phase)
        {
            if (p.Phase.Length > 0) AddPhaseTime(p, p.Phase, ts - p.PhaseStartTs);
            if (phase.Length > 0)
            {
                // Entering: leave out everything still waiting, including the transition.
                byte code = Code(phase);
                Drop(p, p.A, code);
                Drop(p, p.B, code);
                Drop(p, p.Cur, code);
                for (int i = 0; i < p.SpikeTs.Length; i++)
                    if (p.SpikeTs[i] > ts - 2500) p.SpikeTs[i] = 0;
                p.PhaseStartTs = forced ? p.GapStartTs : ts - 1500;
                if (phase == "loading") Count(p, h => h.Loads++);
                else if (phase == "cutscene") Count(p, h => h.Cutscenes++);
            }
            else
            {
                // Back to gameplay: the first window still holds the transition.
                Drop(p, p.Cur, Code(p.Phase));
                p.Grace = 1;
            }
            p.Phase = phase;
            p.PhaseFps = fps;
        }
        else if (p.Phase.Length > 0)
        {
            Drop(p, p.Cur, Code(p.Phase));
            // The window in which it ends is faster already and says nothing about it.
            if (raw == p.Phase) p.PhaseFps = p.PhaseFps + (fps - p.PhaseFps) * 0.3;
        }
        else if (p.Grace > 0)
        {
            p.Grace--;
            Drop(p, p.Cur, 4);
        }
        else
        {
            // Plain gameplay: the oldest window has waited long enough to count.
            var oldest = p.A;
            Commit(p, oldest);
            oldest.Clear();
            p.A = p.B;
            p.B = p.Cur;
            p.Cur = oldest;
            if (raw.Length == 0 && n >= 4)
                p.BaseFps = p.BaseFps <= 0 ? fps : p.BaseFps + (fps - p.BaseFps) * 0.03;
        }
        p.WinStartTs = ts;
    }

    static void Commit(Proc p, List<Frame> frames)
    {
        foreach (var f in frames)
        {
            p.Session?.Add(f.Ft, f.Stutters);
            if (f.Ts > p.ResetTs) p.Bench?.Add(f.Ft, f.Stutters);
        }
    }

    static void Drop(Proc p, List<Frame> frames, byte code)
    {
        if (p.Ph != null) foreach (var f in frames) p.Ph[(int)(f.Idx & (p.Cap - 1))] = code;
        frames.Clear();
    }

    static void Count(Proc p, Action<Hist> add)
    {
        if (p.Session != null) add(p.Session);
        if (p.Bench != null) add(p.Bench);
    }

    static void AddPhaseTime(Proc p, string phase, double ms)
    {
        if (ms <= 0) return;
        Count(p, h =>
        {
            if (phase == "loading") h.LoadingMs += ms;
            else if (phase == "cutscene") h.CutsceneMs += ms;
            else if (phase == "menu") h.MenuMs += ms;
        });
    }

    // ------------------------------------------------- sessions, benchmarks

    /// <summary>Starts whole-session statistics for a game process.</summary>
    public void BeginSession(int pid)
    {
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p)) { p = new Proc(); _procs[pid] = p; }
            p.Grow();
            p.Session = new Hist();
            p.Bench = null;
            p.Pinned = true;
        }
    }

    /// <summary>
    /// True when the process presents only through the graphics kernel (OpenGL,
    /// Vulkan) and never through DXGI or Direct3D 9.
    /// </summary>
    public bool KernelOnly(int pid)
    {
        lock (_gate) return _procs.TryGetValue(pid, out var p) && double.IsNegativeInfinity(p.LastRuntimeTs);
    }

    public Hist? GetSession(int pid)
    {
        lock (_gate) return _procs.TryGetValue(pid, out var p) ? p.Session?.Clone() : null;
    }

    public void EndSession(int pid)
    {
        lock (_gate)
            if (_procs.TryGetValue(pid, out var p)) { p.Pinned = false; p.Session = null; p.Bench = null; p.MuteUntil = 0; } // muted while it was behind, it would never be seen again
    }

    /// <summary>Frames of this process are not recorded until the given tick (TickCount64).</summary>
    public void Mute(int pid, long untilTick)
    {
        lock (_gate)
            if (_procs.TryGetValue(pid, out var p)) { p.MuteUntil = untilTick; p.Pending = 0; }
    }

    public void StartBench(int pid)
    {
        lock (_gate)
            if (_procs.TryGetValue(pid, out var p)) { p.Bench = new Hist(); p.ResetTs = p.LastTs; }
    }

    public Hist? StopBench(int pid)
    {
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p)) return null;
            var h = p.Bench;
            p.Bench = null;
            return h;
        }
    }

    // ------------------------------------------------------------- queries

    /// <summary>
    /// Live statistics for a process. The light form (full = false) only fills
    /// the last-second values and is cheap enough to call several times a second.
    /// </summary>
    public bool TryGet(int pid, float[] scratch, bool full, out FrameStats s)
    {
        s = default;
        int n = 0, n1 = 0;
        double sum = 0, sum1 = 0, sq1 = 0;

        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p) || !p.HasLast) return false;
            s.AgeMs = Environment.TickCount64 - p.LastTick;
            s.Phase = p.Phase;
            s.PhaseSec = p.Phase.Length > 0 ? (float)((p.LastTs - p.PhaseStartTs) / 1000.0) : 0;
            s.PhaseFps = (float)p.PhaseFps;
            s.FreezeSeq = p.FreezeSeq;
            s.LastFreezeMs = p.LastFreezeMs;
            s.SpikeSeq = p.SpikeIdx;
            s.ShaderMs = p.CompiledMs + (p.Compiling is { Count: > 0 } ? Math.Max(0, p.LastTs - p.CompileFrom) : 0);
            if (p.Ts == null || p.Ft == null) return true;

            double last = p.LastTs;
            double from = full ? Math.Max(last - WindowMs, p.ResetTs) : Math.Max(last - 1150, p.ResetTs);
            long avail = Math.Min(p.Count, p.Cap);
            for (long k = 0; k < avail && n < scratch.Length; k++)
            {
                int i = (int)((p.Count - 1 - k) & (p.Cap - 1));
                double ts = p.Ts[i];
                if (ts <= from) break;
                float ft = p.Ft[i];
                if (ts > last - 1150 && ft > s.WorstMs) s.WorstMs = ft;
                // The last second is what is on screen now, whatever it is; the
                // rolling statistics only cover gameplay.
                if (ts > last - 1000) { n1++; sum1 += ft; sq1 += (double)ft * ft; }
                if (p.Ph != null && p.Ph[i] != 0) continue;
                scratch[n++] = ft;
                sum += ft;
            }

            Span<double> spikes = stackalloc double[32];
            int ns = 0;
            for (int i = 0; i < p.SpikeTs.Length; i++)
            {
                double t = p.SpikeTs[i];
                if (t <= 0 || t <= p.ResetTs) continue;
                if (t > last - 10_000) s.Stutters10s++;
                if (t > last - 60_000) spikes[ns++] = t;
            }

            // Stutters on a timer (every 1.0 s, every 5 s…) come from something
            // polling in the background, not from the game.
            if (ns >= 6)
            {
                var sorted = spikes[..ns];
                sorted.Sort();
                s.SpikePeriodMs = Period(sorted);
            }
        }

        s.Samples = n;
        s.FramesLastSec = n1;
        if (n1 > 0)
        {
            double mean = sum1 / n1;
            s.Current = (float)(1000.0 / mean);
            s.Jitter = n1 > 2 ? (float)(Math.Sqrt(Math.Max(0, sq1 / n1 - mean * mean)) / mean) : 0;
        }
        if (n == 0 || !full) return true;

        s.Average = (float)(n * 1000.0 / sum);
        Array.Sort(scratch, 0, n);
        s.MedianMs = scratch[n / 2];
        s.P5Fps = 1000f / scratch[Math.Min(n - 1, (int)(n * 0.95))];
        s.Low1 = LowFps(scratch, n, 0.01);
        s.Low01 = LowFps(scratch, n, 0.001);
        return true;
    }

    /// <summary>Copies the most recent frame times, oldest first, for the graph.</summary>
    public int CopyRecent(int pid, float[] dst, int max)
    {
        lock (_gate)
        {
            if (!_procs.TryGetValue(pid, out var p) || p.Ft == null) return 0;
            int n = (int)Math.Min(Math.Min(p.Count, p.Cap), Math.Min(max, dst.Length));
            for (int k = 0; k < n; k++)
                dst[k] = p.Ft[(int)((p.Count - n + k) & (p.Cap - 1))];
            return n;
        }
    }

    /// <summary>
    /// The distance in ms of stutters that come on a timer, 0 when they do not. A few can look even by chance,
    /// so the fewer there are, the more even they have to be.
    /// </summary>
    internal static float Period(ReadOnlySpan<double> sorted)
    {
        int n = sorted.Length - 1;
        if (n < 5) return 0;
        double sum = 0, squares = 0;
        for (int i = 1; i <= n; i++) { double d = sorted[i] - sorted[i - 1]; sum += d; squares += d * d; }
        double mean = sum / n, uneven = Math.Sqrt(Math.Max(0, squares / n - mean * mean)) / mean;
        return mean >= 250 && uneven < (n >= 11 ? 0.10 : n >= 7 ? 0.06 : 0.04) ? (float)mean : 0;
    }

    static float LowFps(float[] sorted, int n, double fraction)
    {
        int k = Math.Max(1, (int)Math.Ceiling(n * fraction));
        double sum = 0;
        for (int i = n - k; i < n; i++) sum += sorted[i];
        return (float)(k * 1000.0 / sum);
    }

    // ---------------------------------------------------------------- flush

    bool _live;

    /// <summary>
    /// Ask Windows for new frames four times a second while something is being
    /// measured, once a second while only waiting for a game to start.
    /// </summary>
    public bool Live
    {
        set
        {
            if (_live == value) return;
            _live = value;
            try { _flush?.Change(value ? 250 : 1000, value ? 250 : 1000); } catch (ObjectDisposedException) { }
        }
    }

    const int PropsSize = 120, NameBytes = 1024;
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int ControlTraceW(ulong handle, string name, IntPtr props, uint control);

    IntPtr _props;

    void FlushSession()
    {
        try
        {
            if (_session == null) return;
            int total = PropsSize + 2 * NameBytes;
            if (_props == IntPtr.Zero) _props = Marshal.AllocHGlobal(total);
            for (int i = 0; i < total; i += 8) Marshal.WriteInt64(_props, i, 0);
            Marshal.WriteInt32(_props, 0, total);                       // Wnode.BufferSize
            Marshal.WriteInt32(_props, 112, PropsSize + NameBytes);     // LogFileNameOffset
            Marshal.WriteInt32(_props, 116, PropsSize);                 // LoggerNameOffset
            ControlTraceW(0, SessionName, _props, 3 /* EVENT_TRACE_CONTROL_FLUSH */);
        }
        catch { }
    }

    public void Dispose()
    {
        _closing = true;
        try { _flush?.Dispose(); } catch { }
        try { _session?.Dispose(); } catch { }
    }
}
