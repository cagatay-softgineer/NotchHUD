namespace NotchHUD;

/// <summary>What the notch does for the stutter replay: records while a game is in front, and keeps the recording.</summary>
sealed partial class NotchWindow
{
    readonly BlackBox _box = new();
    ReplayForm? _replayForm;
    int _tapedStutters;
    DriverTrace? _drivers;

    void BeginTape(GameSession s)
    {
        _tapedStutters = -1;
        _sensors.JavaAbout = "";
        _sensors.OwnCpu = float.NaN;
        if (_config.Record && !s.Casual) _box.Begin(s.Name, s.Key, s.Start, s.Pid, IsJava(s.Exe) || IsJava(Path.GetFileNameWithoutExtension(s.Exe)));
    }

    /// <summary>One second of play goes on the tape.</summary>
    void Tape(GameSession s, long now)
    {
        if (!_config.Record || s.Casual) return;
        static int I(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0 : (int)MathF.Round(v);
        // Counted as they happen: the session's own count waits a second to leave out loading screens, which would blame the wrong moment.
        int all = _stats.SpikeSeq;
        if (_tapedStutters < 0) _tapedStutters = all;
        var m = _sensors;
        _box.Look(new Second
        {
            At = (int)((now - s.StartTick) / 1000), Fps = I(_stats.Current), Worst = I(_stats.WorstMs), Stutters = Math.Max(0, all - _tapedStutters), Phase = _stats.Phase ?? "",
            Cpu = I(m.CpuLoad), Core = I(m.CpuMaxThread), Gpu = I(m.GpuLoad), Vram = I(m.VramPct), Ram = I(m.RamPct), Disk = I(m.DiskReadMBs), GpuTemp = I(m.GpuTemp), CpuClock = I(m.CpuClockMHz), Shaders = m.ShaderMs,
        }, m);
        _tapedStutters = all;

        // Drivers keep taking a core: find out which one, once a session.
        if (_drivers == null && _box.DriverSeconds >= 20)
        {
            _drivers = new DriverTrace();
            _drivers.Run(name => { if (name.Length > 0) _box.Named(name); });
        }
    }

    void EndTape(bool keep)
    {
        _drivers = null;
        if (_box.Tape == null) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { if (_box.End(out var start) is { } packed && keep) Recording.Save(packed, start); }
            catch (Exception ex) { Log.Write("keeping the recording: " + ex.Message); }
        });
        (_sensors.JavaPauseMs, _sensors.DriverPct, _sensors.OtherDiskMBs, _sensors.OwnCpu, _sensors.StartedName) = (0, 0, 0, float.NaN, "");
    }

    public void OpenReplay(SessionRecord? session = null)
    {
        if (_replayForm is { IsDisposed: false }) _replayForm.Close();
        var list = History.Snapshot().Where(r => r.Kind == "session" && Recording.Has(r.Start)).OrderByDescending(r => r.Start).ToList();
        _replayForm = new ReplayForm(list, session);
        _replayForm.Show();
    }
}

/// <summary>
/// Names the driver that takes the most processor time: a kernel trace of fifteen seconds. Such a trace costs
/// too much to run all the time, so it only runs when the drivers stood out for a while.
/// </summary>
sealed class DriverTrace
{
    const string Name = "NotchHUD-Drivers";

    /// <summary>Calls back from a worker thread with the driver's file name, "" when it could not be found.</summary>
    public void Run(Action<string> done)
    {
        var t = new Thread(() =>
        {
            string found = "";
            try { found = Look(TimeSpan.FromSeconds(15)); }
            catch (Exception ex) { Log.Write("driver trace: " + ex.Message); }
            Log.Write("driver trace: " + (found.Length > 0 ? found : "nothing stood out"));
            done(found);
        })
        { IsBackground = true, Name = "drivers", Priority = ThreadPriority.BelowNormal };
        t.Start();
    }

    static string Look(TimeSpan time)
    {
        var modules = Modules();
        var spent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        using var session = new Microsoft.Diagnostics.Tracing.Session.TraceEventSession(Name) { StopOnDispose = true, BufferSizeMB = 32 };
        session.EnableKernelProvider(Microsoft.Diagnostics.Tracing.Parsers.KernelTraceEventParser.Keywords.DeferedProcedureCalls | Microsoft.Diagnostics.Tracing.Parsers.KernelTraceEventParser.Keywords.Interrupt);
        session.Source.Kernel.PerfInfoDPC += e => Count((ulong)e.Routine, e.ElapsedTimeMSec);
        session.Source.Kernel.PerfInfoThreadedDPC += e => Count((ulong)e.Routine, e.ElapsedTimeMSec);
        session.Source.Kernel.PerfInfoISR += e => Count((ulong)e.Routine, e.ElapsedTimeMSec);
        using var stop = new System.Threading.Timer(_ => { try { session.Stop(); } catch { } }, null, time, Timeout.InfiniteTimeSpan);
        session.Source.Process();
        return Top(spent, time.TotalMilliseconds);

        void Count(ulong routine, double ms)
        {
            string m = ModuleAt(modules, routine);
            if (m.Length > 0 && ms is > 0 and < 1000) spent[m] = spent.GetValueOrDefault(m) + ms;
        }
    }

    /// <summary>The driver with the most time, when it is worth naming. Windows' own core is not.</summary>
    internal static string Top(Dictionary<string, double> spent, double totalMs)
    {
        var top = spent.Where(m => m.Key.ToLowerInvariant() is not ("ntoskrnl.exe" or "hal.dll")).OrderByDescending(m => m.Value).FirstOrDefault();
        return top.Key != null && top.Value >= totalMs * 0.02 ? top.Key : "";
    }

    internal static string ModuleAt(List<(ulong start, string name)> modules, ulong address)
    {
        int lo = 0, hi = modules.Count - 1, at = -1;
        while (lo <= hi) { int mid = (lo + hi) / 2; if (modules[mid].start <= address) { at = mid; lo = mid + 1; } else hi = mid - 1; }
        return at < 0 || address - modules[at].start > 200UL << 20 ? "" : modules[at].name;
    }

    /// <summary>Where every loaded driver starts. Windows shows this to administrators only.</summary>
    static List<(ulong start, string name)> Modules()
    {
        var bases = new IntPtr[4096];
        var list = new List<(ulong, string)>();
        if (!EnumDeviceDrivers(bases, bases.Length * IntPtr.Size, out int need)) return list;
        var name = new System.Text.StringBuilder(260);
        foreach (var b in bases.Take(Math.Min(bases.Length, need / IntPtr.Size)))
            if (b != IntPtr.Zero && GetDeviceDriverBaseName(b, name, name.Capacity) > 0) list.Add(((ulong)b, name.ToString()));
        return list.OrderBy(m => m.Item1).ToList();
    }

    [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool EnumDeviceDrivers([System.Runtime.InteropServices.Out] IntPtr[] bases, int size, out int needed);
    [System.Runtime.InteropServices.DllImport("psapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetDeviceDriverBaseName(IntPtr module, System.Text.StringBuilder name, int size);
}
