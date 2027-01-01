namespace NotchHUD;

/// <summary>What the notch does for the Cockpit and for knowing the running game's settings.</summary>
sealed partial class NotchWindow
{
    CockpitForm? _cockpit;
    GamesForm? _gamesForm;
    bool _covered;                               // the Cockpit fills the screen the notch is on
    readonly List<float>[] _trends = { new(), new(), new(), new(), new() }; // CPU load, GPU load, CPU temp, GPU temp, ping: one value a second
    volatile List<Busy> _programs = new();
    volatile List<GameLine> _gameLines = new();
    Dictionary<int, TimeSpan> _cpuBefore = new();
    long _cpuAt, _linesAt = long.MinValue / 2;
    int _sampling, _listing, _coverTicks;
    List<Played> _played = new();
    int _playedCount = -1;
    string _playedFor = "";

    public bool CockpitOpen => _cockpit is { IsDisposed: false };
    bool OnScreen => _shown && !_covered;

    // ------------------------------------------------------------ opening and closing

    /// <summary>The screen for the Cockpit: the chosen one, else the first that is not the main one. Null when there is none.</summary>
    Screen? CockpitScreen()
    {
        var all = Screen.AllScreens;
        return all.FirstOrDefault(s => s.DeviceName == _config.CockpitScreen) ?? all.FirstOrDefault(s => !s.Primary);
    }

    public void ToggleCockpit()
    {
        _config.Cockpit = !_config.Cockpit;
        _config.Save();
        if (!_config.Cockpit) { CloseCockpit(); return; }
        if (!OpenCockpit())
            ShowAlert(new Alert("own-cockpit", "The Cockpit needs a second screen", "It opens by itself once one is connected · fix: tray menu, Problems and fixes", Theme.Warn), 6000);
    }

    bool OpenCockpit()
    {
        if (CockpitOpen) return true;
        if (CockpitScreen() is not { } screen)
        {
            Problems.Going("own-cockpit", "The Cockpit is on, but there is no second screen to show it on", 0);
            return false;
        }
        Problems.Over("own-cockpit");
        _cockpit = new CockpitForm(screen, CockpitClick)
        {
            Own = kind => _config.CockpitPlans.GetValueOrDefault(PlanKey(kind, true)) ?? _config.CockpitPlans.GetValueOrDefault(PlanKey(kind, false)),
            Keep = (kind, plan, one) =>
            {
                KeepPlan(_config.CockpitPlans, PlanKey(kind, false), PlanKey(kind, true), plan, one);
                _plans++;
                _config.Save();
                FeedCockpit(true);
            },
        };
        _cockpit.Show();
        // Above what is on that screen now, without staying on top of what is opened there later.
        SetWindowPos(_cockpit.Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        Log.Write($"cockpit opened on {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height}");
        _linesAt = long.MinValue / 2;
        FeedCockpit(true);
        CoverNotch();
        return true;
    }

    void CloseCockpit()
    {
        if (_cockpit is { IsDisposed: false }) { _cockpit.Close(); _cockpit.Dispose(); Log.Write("cockpit closed"); }
        _cockpit = null;
        Problems.Over("own-cockpit");
        CoverNotch();
    }

    int _plans;

    /// <summary>
    /// Keeps an arrangement ("" for the standard one) for everything or for the game that runs. Without a game
    /// both keys are the same: the one for the game must then not be taken away again.
    /// </summary>
    internal static void KeepPlan(Dictionary<string, string> plans, string all, string game, string plan, bool one)
    {
        string key = one ? game : all;
        if (plan.Length > 0) plans[key] = plan; else plans.Remove(key);
        if (!one && game != all) plans.Remove(game); // for everything means for this game too
    }

    /// <summary>Under which name an arrangement is kept: the kind of screen, for one game or for everything.</summary>
    string PlanKey(string kind, bool one) => one && _session is { Casual: false } s ? $"{kind}|{(s.Key == "Minecraft" ? "Minecraft|" + s.Name : s.Key)}" : kind;

    public void ArrangeCockpit()
    {
        if (!CockpitOpen) { if (!_config.Cockpit) ToggleCockpit(); if (!CockpitOpen) return; }
        _cockpit!.Arrange();
    }

    /// <summary>Screens come and go: follow them. Called every few seconds.</summary>
    void WatchCockpit()
    {
        if (!_config.Cockpit || _preview) return;
        if (CockpitScreen() is not { } screen)
        {
            if (CockpitOpen) { _cockpit!.Close(); _cockpit.Dispose(); _cockpit = null; }
            Problems.Going("own-cockpit", "The Cockpit is on, but there is no second screen to show it on", 0);
        }
        else if (!CockpitOpen) OpenCockpit();
        else if (_cockpit!.ScreenName != screen.DeviceName || _cockpit.Bounds != screen.Bounds) _cockpit.PlaceOn(screen);
    }

    /// <summary>
    /// The Cockpit shows everything the notch does, so on the same screen the notch steps aside. It comes back
    /// for the details panel, and when a game or another window lies over the top of the Cockpit.
    /// </summary>
    void CoverNotch(bool steady = false)
    {
        bool cover = CockpitOpen && !_panel && _cockpit!.ScreenName == TargetScreen.DeviceName && _cockpit.InView;
        if (cover == _covered) { _coverTicks = 0; return; }
        if (steady && ++_coverTicks < 3) return; // something that only passes by, such as a menu
        _coverTicks = 0;
        _covered = cover;
        _drawn = 0;
        if (!_shown) return;
        if (cover) { _animTimer.Stop(); Hide(); }
        else { Show(); UpdateLayout(Environment.TickCount64); Render(); }
    }

    void CockpitClick(string card)
    {
        Form? f = null;
        switch (card)
        {
            case "close": ToggleCockpit(); return;
            case "media toggle": case "media next": case "media previous": _media.Do(card[6..]); return;
            case "settings": OpenGames(); f = _gamesForm; break;
            case "insight": ShowProblems(); f = _problemsForm; break;
            case "recent": case "timeline": OpenHistory(); f = _history; break;
            case "cpu": case "gpu": case "parts": OpenHealth(); f = _healthForm; break;
            case "programs": case "net": OpenLive(); f = _liveForm; break;
        }
        if (f == null || !CockpitOpen) return;
        // Next to where the click was, not over the game.
        var r = _cockpit!.Bounds;
        f.Location = new Point(r.X + Math.Max(0, (r.Width - f.Width) / 2), r.Y + Math.Max(0, (r.Height - f.Height) / 2));
    }

    public void OpenGames()
    {
        if (_gamesForm is { IsDisposed: false }) { _gamesForm.Activate(); return; }
        _gamesForm = new GamesForm(_config, Rig.Now(_sensors), _session is { Casual: false } s ? (s.Key, s.Name) : ("", ""), () => { _linesAt = long.MinValue / 2; if (_session is { Casual: false } g) ReadGame(g); });
        _gamesForm.Show();
    }

    string _goalUsed = "Automatic";

    /// <summary>Settings changed: another screen, theme or goal.</summary>
    void CockpitConfig()
    {
        WatchCockpit();
        CoverNotch();
        FeedCockpit(true);
        if (_goalUsed == _config.Goal) return;
        _goalUsed = _config.Goal;
        _linesAt = long.MinValue / 2;
        if (_session is { Casual: false } s) ReadGame(s);
    }

    // ------------------------------------------------------------ readings

    void Trends()
    {
        float[] v = { _sensors.CpuLoad, _sensors.GpuLoad, _sensors.CpuTemp, _sensors.GpuTemp, _net.LastMs };
        for (int i = 0; i < v.Length; i++)
        {
            // A temperature of zero is a sensor that does not answer.
            _trends[i].Add(i is 2 or 3 && v[i] <= 0 ? float.NaN : v[i]);
            if (_trends[i].Count > 360) _trends[i].RemoveRange(0, 60);
        }
    }

    void FeedCockpit(bool second)
    {
        bool phone = _phone is { Watched: true };
        if (!CockpitOpen && !phone) return;
        if (second)
        {
            if (_tick % 8 == 0) SamplePrograms();
            long now = Environment.TickCount64;
            if (now - _linesAt > 600_000 && _sensors.Gpu != null) { _linesAt = now; ListGames(); }
        }
        string theme = _modeTheme.Length > 0 && _session is { Casual: false } ? _modeTheme : _config.CockpitTheme.Length > 0 ? _config.CockpitTheme : _config.Accent;
        string game = _session is { Casual: false } g ? g.Name : "";
        var data = Gather();
        if (phone && second) _phone!.Feed(data, Theme.Get(theme));
        if (!CockpitOpen) return;
        _cockpit!.GameName = game;
        _cockpit.SingFps = _config.CockpitFps;
        _cockpit.Inflate = _config.LyricWord == "Inflate";
        _cockpit.BeatStrength = _config.CockpitBeat switch { "Off" => 0, "Soft" => 0.55f, _ => 1 };
        _cockpit.DelayFor ??= o => _config.MusicDelayFor(o.Name, o.Bluetooth);
        _cockpit.OwnForGame = new[] { "wide", "small", "tall" }.Any(k => game.Length > 0 && _config.CockpitPlans.ContainsKey(PlanKey(k, true)));
        _cockpit.Feed(data, theme, _config.Motion && _config.Animate, _config.MotionFps, second, $"{_plans}|{game}");
    }

    /// <summary>Everything the Cockpit shows, from what is already known. Nothing here waits.</summary>
    CockpitData Gather()
    {
        var m = _sensors;
        var s = _session is { Casual: false } g ? g : null;
        var (_, jitter, loss) = _net.Net.Get();
        var d = new CockpitData
        {
            Now = DateTime.Now, InGame = s != null, Music = m.NowPlaying, UptimeMin = (int)(Environment.TickCount64 / 60_000),
            CpuName = m.Cpu?.Name ?? "", GpuName = m.Gpu?.Name ?? "", CpuThrottle = m.CpuThrottle, GpuThrottle = m.GpuThrottle,
            CpuLoad = m.CpuLoad, CpuTemp = m.CpuTemp, CpuClock = m.CpuClockMHz, CpuPower = m.CpuPowerW > 0 ? m.CpuPowerW : float.NaN, CpuTop = m.CpuMaxThread, Threads = m.ThreadLoads,
            GpuLoad = m.GpuLoad, GpuTemp = m.GpuTemp, GpuClock = m.GpuClockMHz, GpuPower = m.GpuPowerW, GpuHotSpot = m.GpuHotSpot, GpuFan = m.GpuFanRpm,
            VramUsed = m.VramUsedMB, VramTotal = m.VramTotalMB, RamUsed = m.RamUsedGB, RamTotal = m.RamTotalGB,
            CpuWarn = _config.CpuWarn, CpuHot = _config.CpuHot, GpuWarn = _config.GpuWarn, GpuHot = _config.GpuHot, PingWarn = _config.PingWarn, PingHot = _config.PingHot,
            CpuLoads = _trends[0], GpuLoads = _trends[1], CpuTemps = _trends[2], GpuTemps = _trends[3], Pings = _trends[4],
            Ping = _net.LastMs, PingJitter = jitter, PingLoss = _net.Blocked ? float.NaN : loss, RouterPing = _net.Router.Samples > 0 ? _net.Router.Get().avg : float.NaN, Down = _net.DownMbit, Up = _net.UpMbit,
            Programs = _programs, Games = _gameLines, Track = _config.NowPlaying ? _media.Now : Track.None, Cover = _config.NowPlaying ? _media.Cover : null, Voice = VoiceNow(), Stream = StreamNow(), Extra = ExtraCards(), Error = _frames.Error is { } e ? "FPS cannot be measured: " + e : "",
        };
        if (_config.Lyrics && d.Track.Title.Length > 0) d.Lyrics = _lyrics.For(d.Track);
        d.Inflate = _config.LyricWord == "Inflate";
        if (_alert != null && Environment.TickCount64 < _alertUntil) d.Alert = _alert;
        foreach (var h in m.Health.Where(h => h.Group is "Storage" or "Cooling" or "Battery").OrderByDescending(h => h.Level)) d.Parts.Add((h.Name, h.Value, h.Level));

        if (s != null)
        {
            d.Game = s.Name;
            d.Icon = s.Icon;
            d.PlayedSec = (int)((Environment.TickCount64 - s.StartTick) / 1000);
            d.Benching = s.Benching;
            d.Phase = !_inGame ? "in the background" : _stats.Phase is { Length: > 0 } p ? PhaseName(p) : "";
            (d.Fps, d.Avg, d.Low1, d.Low01, d.Median, d.Jitter, d.Stutters) = (_stats.Current, _stats.Average, _stats.Low1, _stats.Low01, _recentMedian, _stats.Jitter, _stats.Stutters10s);
            (d.Score, d.Limit) = (_advisor.Score, _advisor.Tag);
            (d.Frames, d.FrameCount) = (_recent, _recentN);
            (d.Timeline, d.TimelineSec) = (s.Timeline, s.BucketSec);
            if (s.Usual is { Lo: > 0 } u) (d.UsualLo, d.UsualHi) = (u.Lo, u.Hi);
            d.Events = s.Events;
            d.Advice = s.Advice;
            foreach (string i in _advisor.Insights) d.Insights.Add((i, 0));
        }
        else if (_inApp && _appFps > 0) d.AppFps = _appFps;
        if (s == null && (_lastRecord ?? History.All().LastOrDefault(r => r.Kind == "session")) is { } last) d.Events = last.Events;
        foreach (var p in Problems.Snapshot().Where(p => p.Open && (p.Lasting || DateTime.Now - p.Last < TimeSpan.FromHours(s != null ? 1 : 24))).OrderByDescending(p => p.Level).ThenByDescending(p => p.Last).Take(5)) d.Insights.Add((p.What, p.Level));

        var all = History.All();
        string key = s != null ? s.Key + "|" + s.Name : "";
        if (all.Count != _playedCount || key != _playedFor)
        {
            (_playedCount, _playedFor) = (all.Count, key);
            var mine = all.Where(r => r.Kind == "session" && (s == null || string.Equals(r.Exe, s.Key, StringComparison.OrdinalIgnoreCase) && (s.Key != "Minecraft" || r.Game == s.Name)));
            _played = mine.OrderByDescending(r => r.Start).Take(14).Select(r => new Played(r.Game, r.Start, r.Seconds, r.Avg, r.Low1)).ToList();
        }
        d.Sessions = _played;
        return d;
    }

    /// <summary>The busiest programs, worked out off the window's thread from the processor time each used since the last look.</summary>
    void SamplePrograms()
    {
        if (Interlocked.Exchange(ref _sampling, 1) != 0) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                long now = Environment.TickCount64;
                double sec = (now - _cpuAt) / 1000.0;
                var cpu = new Dictionary<int, TimeSpan>();
                var sum = new Dictionary<string, (double cpu, double ram)>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in Processes.All())
                {
                    if (p.Pid is 0 or 4 || p.Name is "Idle" or "Memory Compression") continue;
                    cpu[p.Pid] = p.Cpu;
                    double used = _cpuBefore.TryGetValue(p.Pid, out var old) && sec is > 0.3 and < 20 ? Math.Max(0, (p.Cpu - old).TotalSeconds / (sec * Environment.ProcessorCount) * 100) : 0;
                    var t = sum.GetValueOrDefault(p.Name);
                    sum[p.Name] = (t.cpu + used, t.ram + p.WorkingSet / 1048576.0);
                }
                bool first = _cpuBefore.Count == 0;
                (_cpuBefore, _cpuAt) = (cpu, now);
                if (!first) _programs = sum.OrderByDescending(p => Math.Round(p.Value.cpu, 1)).ThenByDescending(p => p.Value.ram).Take(16).Select(p => new Busy(p.Key, (float)p.Value.cpu, (float)p.Value.ram)).ToList();
            }
            catch (Exception ex) { Log.Write("busiest programs: " + ex.Message); }
            finally { Volatile.Write(ref _sampling, 0); }
        });
    }

    // ------------------------------------------------------------ games and their settings

    /// <summary>The games played last, each with one line of advice, for the Cockpit without a game.</summary>
    void ListGames()
    {
        if (Interlocked.Exchange(ref _listing, 1) != 0) return;
        var rig = Rig.Now(_sensors);
        var history = History.Snapshot();
        var goals = new Dictionary<string, string>(_config.GameGoals);
        string usual = _config.Goal;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var games = GameLibrary.All();
                DateTime Last(FoundGame g) => history.Where(r => GameAdvisor.Mine(r, g)).Select(r => r.Start).DefaultIfEmpty(DateTime.MinValue).Max();
                var lines = new List<GameLine>();
                foreach (var g in games.Select(g => (g, at: Last(g))).OrderByDescending(x => x.at).ThenByDescending(x => x.g.Info != null).Take(14))
                {
                    var a = GameAdvisor.For(g.g, GameLibrary.Read(g.g), rig, history, goals.GetValueOrDefault(GoalKey(g.g), usual));
                    int todo = a.Todo.Count();
                    if (!a.Measured && a.Verdict.LastIndexOf(". ", StringComparison.Ordinal) is > 0 and var dot) a.Verdict = a.Verdict[(dot + 2)..]; // one line has room for the outcome only
                    lines.Add(new GameLine(g.g.Name, todo > 0 && a.Measured && a.Level > 0 ? $"{todo} setting{(todo == 1 ? "" : "s")} to change. {a.Verdict}" : a.Verdict, a.Measured ? a.Level : 0));
                }
                _gameLines = lines;
            }
            catch (Exception ex) { Log.Write("listing games: " + ex); }
            finally { Volatile.Write(ref _listing, 0); }
        });
    }

    internal static string GoalKey(FoundGame g) => g.Key == "Minecraft" ? "Minecraft|" + g.Name : g.Key.Length > 0 ? g.Key : g.Name;

    /// <summary>
    /// Looks up the running game and reads its settings, off the window's thread. Again every minute,
    /// because they can be changed while it runs.
    /// </summary>
    void ReadGame(GameSession s)
    {
        if (s.Casual || Interlocked.Exchange(ref s.Reading, 1) != 0) return;
        var rig = Rig.Now(_sensors);
        var goals = new Dictionary<string, string>(_config.GameGoals);
        string usual = _config.Goal;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { ReadNow(s, rig, goals, usual); }
            catch (Exception ex) { Log.Write("reading the game's settings: " + ex); }
            finally { Volatile.Write(ref s.Reading, 0); }
        });
    }

    static void ReadNow(GameSession s, Rig rig, Dictionary<string, string> goals, string usual)
    {
        bool first = s.Found == null;
        var found = s.Found ??= GameLibrary.Running(s.Pid, s.Key, s.Name);
        var now = GameLibrary.Read(found);
        if (now != null)
            lock (s.Seen)
            {
                var values = now.Snapshot();
                int i = s.Seen.FindIndex(x => x.values.Count == values.Count && x.values.All(p => values.TryGetValue(p.Key, out string? v) && v == p.Value));
                if (i >= 0) s.Seen[i] = (s.Seen[i].values, s.Seen[i].times + 1); else s.Seen.Add((values, 1));
            }
        var advice = GameAdvisor.For(found, now, rig, History.Snapshot(), goals.GetValueOrDefault(GoalKey(found), usual));
        // A game NotchHUD has no list entry for keeps the name its window gives it.
        if (found.Info == null) advice.Game = s.Name;
        s.Advice = advice;
        if (first) Log.Write($"game: {found.Name}, list entry {(found.Info != null ? "yes" : "no")}, settings {(now != null ? $"{now.Items.Count} read" : "not found")}");
    }
}
