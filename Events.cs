using System.Collections.Concurrent;
using System.Diagnostics.Eventing.Reader;

namespace NotchHUD;

/// <summary>One Windows event worth showing. Severity: 1 warning, 2 serious.</summary>
public sealed class WinEvent
{
    public DateTime Time { get; init; }
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public int Severity { get; init; }
    public string App { get; init; } = "";   // for crashes and hangs: the program's name without ".exe"
    public int Count { get; set; } = 1;      // identical events in quick succession are folded together

    /// <summary>Entry in the <see cref="Guide"/>, and what the codes in this event say beyond it.</summary>
    public string Help { get; init; } = "";
    public string Why { get; init; } = "";
    public string[]? Fix { get; init; }
    /// <summary>The report file this event is about. Windows logs the same one again each time it tries to send it.</summary>
    public string Dump { get; init; } = "";
}

/// <summary>
/// Follows the Windows event logs and picks out the entries that matter:
/// hardware errors, unexpected shutdowns, blue screens, disk trouble, graphics
/// driver crashes, program crashes and malware detections. Everything else
/// in the logs is ignored.
/// </summary>
sealed class WinEvents : IDisposable
{
    const string SystemLog = "System", AppLog = "Application", DefenderLog = "Microsoft-Windows-Windows Defender/Operational";

    // Only these reach the classifier; the rest of the logs is far too chatty.
    const string SystemFilter = "(Level>=1 and Level<=3)";
    const string AppFilter = "((Level>=1 and Level<=3) or (Provider[@Name='Windows Error Reporting'] and EventID=1001))";
    const string DefenderFilter = "(EventID=1116 or EventID=1117)";

    readonly List<EventLogWatcher> _watchers = new();
    readonly List<WinEvent> _recent = new();
    readonly ConcurrentQueue<WinEvent> _pending = new();
    readonly object _gate = new();

    /// <summary>Newest first, at most 60 events from the last day.</summary>
    public IReadOnlyList<WinEvent> Recent
    {
        get { lock (_gate) return _recent.ToList(); }
    }

    public void Start()
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            // The last day first, so the window has something to show. Serious
            // events from the last two hours also alert once: a crash that led
            // to this very start-up is exactly what the user wants to hear about.
            Backfill(SystemLog, SystemFilter);
            Backfill(AppLog, AppFilter);
            Backfill(DefenderLog, DefenderFilter);
            Watch(SystemLog, SystemFilter);
            Watch(AppLog, AppFilter);
            Watch(DefenderLog, DefenderFilter);
        });
    }

    void Backfill(string log, string filter)
    {
        try
        {
            string query = $"*[System[{filter} and TimeCreated[timediff(@SystemTime) <= 86400000]]]";
            using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, query));
            for (EventRecord? e; (e = reader.ReadEvent()) != null;)
            {
                using (e)
                {
                    var ev = Classify(e);
                    if (ev == null || ev.Time < DateTime.Now.AddDays(-1)) continue; // an old report sent again
                    Add(ev, alert: ev.Severity >= 2 && ev.Time > DateTime.Now.AddHours(-2));
                }
            }
        }
        catch (Exception ex) { Unreadable(log, ex); }
    }

    void Watch(string log, string filter)
    {
        try
        {
            var w = new EventLogWatcher(new EventLogQuery(log, PathType.LogName, $"*[System[{filter}]]"));
            w.EventRecordWritten += (_, args) =>
            {
                try
                {
                    using var rec = args.EventRecord;
                    if (rec == null) return;
                    var ev = Classify(rec);
                    if (ev != null && ev.Time > DateTime.Now.AddDays(-1)) Add(ev, alert: true);
                }
                catch (Exception ex) { Log.Write("Event handling failed: " + ex.Message); }
            };
            w.Enabled = true;
            _watchers.Add(w);
        }
        catch (Exception ex) { Unreadable(log, ex); }
    }

    static void Unreadable(string log, Exception ex)
    {
        Log.Write($"event log '{log}': {ex.Message}");
        // The Defender log is missing whenever another virus scanner is in use.
        if (log != DefenderLog) Problems.Going("own-events", $"The Windows log '{log}' cannot be read", 1, $"Windows says: {ex.Message.TrimEnd('.')}.", same: log);
    }

    void Add(WinEvent ev, bool alert)
    {
        bool fresh = true;
        lock (_gate)
        {
            // The same problem logged again within a minute is one problem.
            var same = _recent.FirstOrDefault(x => x.Key == ev.Key && (ev.Dump.Length > 0 ? x.Dump == ev.Dump : Math.Abs((x.Time - ev.Time).TotalSeconds) < 60));
            if (same != null && ev.Dump.Length > 0) return;
            if (same != null) { same.Count++; fresh = false; }
            else
            {
                _recent.Add(ev);
                _recent.Sort((a, b) => b.Time.CompareTo(a.Time));
                if (_recent.Count > 60) _recent.RemoveRange(60, _recent.Count - 60);
            }
        }
        if (ev.Help.Length > 0)
            Problems.Happened(ev.Help, $"{ev.Title}: {ev.Detail}", ev.Severity, ev.Why, ev.Fix, "", ev.Time, ev.App);
        if (!fresh) return;
        Log.Write($"event: [{ev.Severity}] {ev.Title}: {ev.Detail}");
        if (alert)
        {
            _pending.Enqueue(ev);
            while (_pending.Count > 20) _pending.TryDequeue(out _);
        }
    }

    /// <summary>
    /// The next event worth interrupting the user for, or null. Serious events
    /// always qualify; a crash or hang only when it was the game being played.
    /// </summary>
    public WinEvent? NextAlert(string? gameExe)
    {
        while (_pending.TryDequeue(out var ev))
        {
            bool theGame = ev.App.Length > 0 && gameExe is { Length: > 0 }
                           && string.Equals(ev.App, gameExe, StringComparison.OrdinalIgnoreCase);
            if (ev.Severity >= 2 || theGame) return ev;
        }
        return null;
    }

    // ------------------------------------------------ what counts as important

    static WinEvent? Classify(EventRecord e)
    {
        string provider = e.ProviderName ?? "";
        int id = e.Id;
        string title, advice = "", help, why = "", dump = "";
        string[]? fix = null;
        DateTime time = e.TimeCreated ?? DateTime.Now;
        void Because(Reason r) => (advice, why, fix) = (r.Short, r.Why, r.Fix);
        int sev = 2;
        string app = "";

        bool Is(string name) => provider.Equals(name, StringComparison.OrdinalIgnoreCase);

        if (Is("Microsoft-Windows-WHEA-Logger"))
        {
            // Level 3 is a fault the hardware repaired by itself.
            bool corrected = e.Level == 3;
            title = corrected ? "Hardware error, corrected" : "Hardware error (WHEA)";
            advice = corrected ? "it repaired itself; watch whether more follow" : "undo overclocks and memory profiles, then test the hardware";
            help = corrected ? "win-corrected" : "win-whea";
            sev = corrected ? 1 : 2;
        }
        else if (Is("Microsoft-Windows-Kernel-Power") && id == 41)
        {
            title = "Unexpected shutdown";
            advice = "the PC lost power or reset; check the power supply and temperatures";
            help = "win-power";
            if (uint.TryParse(Prop(e, 0), out uint stop) && stop != 0) Because(Explain.Stop(stop));
        }
        else if (Is("Microsoft-Windows-WER-SystemErrorReporting") && id == 1001)
        {
            title = "Blue screen";
            help = "win-bsod";
            if (Explain.StopCode(Prop(e, 0)) is var code and not 0) Because(Explain.Stop(code));
            else advice = "Windows crashed and restarted; update drivers, undo overclocks";
        }
        else if (Is("Display") && id == 4101)
        {
            title = "Graphics driver crashed";
            advice = "it stopped responding and recovered; update or roll back the driver";
            help = "win-gpu-crash";
        }
        else if (provider.Equals("amdkmdag", StringComparison.OrdinalIgnoreCase)
                 || provider.Equals("amdwddmg", StringComparison.OrdinalIgnoreCase)
                 || provider.Equals("nvlddmkm", StringComparison.OrdinalIgnoreCase))
        {
            title = "Graphics driver error";
            advice = "ignore a single one; reinstall the driver if they come with stutter";
            help = "win-gpu-error";
            sev = 1;
        }
        else if (Is("Windows Error Reporting") && id == 1001)
        {
            // Information-level report of a hardware hang: LiveKernelEvent 141 is a graphics card that stopped answering.
            string text = Format(e);
            if (!text.Contains("LiveKernelEvent", StringComparison.OrdinalIgnoreCase)) return null;
            // The report names its kind in the dump path: ...\LiveKernelReports\<Category>\...
            string category = "";
            int at = text.IndexOf("LiveKernelReports\\", StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                string rest = text[(at + 18)..];
                int end = rest.IndexOfAny(new[] { '\\', '\r', '\n' });
                category = end > 0 ? rest[..end] : "";
                if (category.EndsWith(".dmp", StringComparison.OrdinalIgnoreCase)) category = category[..category.IndexOf('-')];
            }
            // The code says what it was. Most are reports about a wait nobody noticed.
            string kind = Prop(e, 5);
            var (reason, severity, id2) = Explain.Hang(kind, category);
            (sev, help) = (severity, id2);
            Because(reason);
            title = sev >= 2 ? "Graphics card stopped answering" : "Driver report" + (kind.Length > 0 ? $" ({kind})" : "");
            // Windows logs a report again whenever it tries to send it, weeks later too. Its file name has the real time.
            (dump, var made) = DumpOf(text);
            if (made is { } real && real < time) time = real;
            provider += ":" + category + kind;
        }
        else if (Is("disk") && id is 7 or 11 or 15 or 52 or 153)
        {
            title = "Disk error";
            advice = "a drive reported bad blocks or failed commands; back up and check its health";
            help = "win-disk";
        }
        else if (Is("disk") && id == 51)
        {
            title = "Disk error";
            advice = "a drive did not answer for a moment; check its health and cable";
            help = "win-paging";
            sev = 1;
        }
        else if (Is("Ntfs") && id == 55)
        {
            title = "File system corruption";
            advice = "back up, then run chkdsk";
            help = "win-ntfs";
        }
        else if ((Is("stornvme") || Is("storahci") || Is("storport")) && id is 129 or 153)
        {
            title = "Drive reset";
            advice = "it stopped answering for a moment; update its firmware, check its cable";
            help = "win-reset";
            sev = 1;
        }
        else if (Is("Microsoft-Windows-Kernel-Processor-Power") && id == 37)
        {
            title = "CPU speed limited";
            advice = "the BIOS holds it below full speed; check charger, power mode and heat";
            help = "win-cpu-limit";
            sev = 1;
        }
        else if (Is("Microsoft-Windows-Windows Defender") && id is 1116 or 1117)
        {
            title = id == 1116 ? "Malware detected" : "Malware action taken";
            advice = "open Windows Security to review it";
            help = "win-malware";
        }
        else if (Is("Application Error") && id == 1000)
        {
            app = StripExe(Prop(e, 0));
            title = $"{(app.Length > 0 ? app : "A program")} crashed";
            Because(Explain.Crash(app.Length > 0 ? app : "The program", Prop(e, 6), Prop(e, 3)));
            help = "win-crash";
            if (string.Equals(Prop(e, 10), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            {
                // The log goes back days: a crash of the version before this one says nothing about this one.
                if (!ThisVersion(Prop(e, 1))) return null;
                (help, why, fix, advice) = ("own-crash", "", null, "a mistake in NotchHUD, not in your PC");
            }
            sev = 1;
        }
        else if (Is("Application Hang") && id == 1002)
        {
            app = StripExe(Prop(e, 0));
            title = $"{(app.Length > 0 ? app : "A program")} stopped responding";
            advice = "it was busy, or waiting for a disk or driver";
            help = "win-apphang";
            sev = 1;
        }
        else return null;

        string detail = advice.Length > 0 ? advice : FirstLine(Format(e));
        string key = $"{provider}:{id}:{app}";
        return new WinEvent
        {
            Time = time,
            Key = key,
            Title = title,
            Detail = Clip(detail, 140),
            Severity = sev,
            App = app,
            Help = help, Why = why, Fix = fix, Dump = dump,
        };
    }

    /// <summary>Name and time of the report file in a driver-hang event: "WATCHDOG-20261128-0242.dmp".</summary>
    internal static (string name, DateTime? made) DumpOf(string text)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, @"[^\\/\s]*-(\d{8}-\d{4})[^\\/\s]*\.dmp", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return ("", null);
        return (m.Value, DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t : null);
    }

    /// <summary>Whether a crash report's file version, such as 3.0.1.0, is the version that runs now. Unknown counts as yes.</summary>
    internal static bool ThisVersion(string file) => !Version.TryParse(file, out var v) || (v.Major, v.Minor, Math.Max(v.Build, 0)) == (Updater.Current.Major, Updater.Current.Minor, Updater.Current.Build);

    static string Prop(EventRecord e, int i)
    {
        try { return i < e.Properties.Count ? e.Properties[i].Value?.ToString() ?? "" : ""; }
        catch { return ""; }
    }

    static string Format(EventRecord e)
    {
        try { return e.FormatDescription() ?? ""; }
        catch { return ""; }
    }

    static string StripExe(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;

    static string FirstLine(string text)
    {
        int nl = text.IndexOfAny(new[] { '\r', '\n' });
        return (nl >= 0 ? text[..nl] : text).Trim();
    }

    static string Clip(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    public void Dispose()
    {
        foreach (var w in _watchers)
        {
            try { w.Enabled = false; w.Dispose(); } catch { }
        }
        _watchers.Clear();
    }
}
