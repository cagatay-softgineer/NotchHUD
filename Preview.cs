using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>
/// Developer aid: <c>NotchHUD --preview &lt;folder&gt;</c> renders every theme in its
/// main views with sample readings and saves one PNG per theme plus a gallery.
/// Nothing is measured and no overlay is shown.
/// </summary>
sealed partial class NotchWindow
{
    Action<Bitmap>? _capture;

    public static void RenderPreviews(string dir)
    {
        Directory.CreateDirectory(dir);
        using var win = new NotchWindow(preview: true);
        win.PreparePreview();
        var gallery = new List<(string name, Bitmap shot)>();
        foreach (string name in Theme.AccentNames)
        {
            var shots = win.PreviewTheme(name);
            using var sheet = Stack(shots, name, Theme.Get(name));
            sheet.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
            gallery.Add((name, (Bitmap)shots[0].Clone()));
            foreach (var b in shots) b.Dispose();
        }
        using var all = Stack(gallery.Select(g => g.shot).ToList(), "All themes · game view", null, gallery.Select(g => g.name).ToList());
        all.Save(Path.Combine(dir, "_gallery.png"), ImageFormat.Png);
        foreach (var (_, b) in gallery) b.Dispose();
        win.PreviewLayouts(dir);
        win.PreviewSettings(dir);
        CockpitPreview.Render(dir);
    }

    /// <summary>Rows built by the real layout pipeline: default layouts, then a custom one.</summary>
    void PreviewLayouts(string dir)
    {
        _config.Accent = "Cyberpunk";
        _config.Layout = new LayoutSet();
        EnsureFonts();
        _session = new GameSession { Name = "Sample Game", Key = "sample", StartTick = Environment.TickCount64 - 754_000 };
        _inGame = true;
        _stats = new FrameStats { Current = 144, Average = 141, Low1 = 112, Low01 = 96, Stutters10s = 2 };
        _fpsShown = 144;
        var shots = new List<Bitmap>();
        var captions = new List<string>();
        void Row(Surface surface, string caption)
        {
            _row.Clear();
            AddModules(_row, surface, false);
            shots.Add(Shoot(View.Compact, new List<Item>(_row), S(32)));
            captions.Add(caption);
        }
        Row(Surface.Game, "game default");
        Row(Surface.WideSystem, "wide sys");

        // Custom: temperatures first, FPS after, load meters on, graph and lows off, clock at the end.
        var game = _config.Layout.Game;
        string[] order = { "cputemp", "gputemp", "fps", "frametime", "cpuload", "gpuload", "score", "status", "clock" };
        foreach (var slot in game) slot.On = order.Contains(slot.Id);
        game.Sort((a, b) => Order(a.Id).CompareTo(Order(b.Id)));
        int Order(string id) { int i = Array.IndexOf(order, id); return i < 0 ? 99 : i; }
        Row(Surface.Game, "game custom");

        // Known apps: their own readings, and what was found.
        void App(string process, string caption, bool wide, Action<AppWatch> set)
        {
            var info = GameList.Current.AppOf(process)!;
            _session = new GameSession { Name = info.Name, Key = process, App = info, Casual = true, StartTick = Environment.TickCount64 - 1_800_000 };
            _app = new AppWatch(info, process);
            set(_app);
            (_inGame, _inApp) = (false, true);
            _row.Clear();
            AddApp(_row, _session, wide);
            shots.Add(Shoot(View.Compact, new List<Item>(_row), S(32)));
            captions.Add(caption);
        }
        _appFps = 60;
        App("blender", "app: Blender", false, w => (w.Gpu, w.Cpu, w.VramMB, w.Enc, w.Dec) = (94, 7, 5200, 0, 0));
        App("obs64", "app: OBS, x264", false, w => { (w.Gpu, w.Cpu, w.Enc) = (22, 38, 0); w.Obs = new ObsEncoder("obs_x264", "x264", false, ""); });
        _appFps = 0;
        App("chrome", "app: browser", false, w => (w.Gpu, w.Cpu, w.Dec, w.RamMB) = (6, 4, 12, 2900));
        _app?.Dispose();
        _app = null;
        _inApp = false;

        _inGame = false;
        var idle = _config.Layout.Idle;
        foreach (var slot in idle) slot.On = slot.Id is "clock" or "date" or "cpuload" or "gpuload" or "ram" or "cputemp";
        Row(Surface.Idle, "idle custom");
        _session = null;

        using var sheet = Stack(shots, "Layouts through the module pipeline", null, captions);
        sheet.Save(Path.Combine(dir, "_layouts.png"), ImageFormat.Png);
        foreach (var b in shots) b.Dispose();
    }

#if TESTS
    /// <summary>Told about every window with what it shows, so that a test can go on with it.</summary>
    internal static Action<Form, string>? Drawn;
#endif

    /// <summary>Screenshots of every Settings page, drawn off-screen.</summary>
    void PreviewSettings(string dir)
    {
        _config.Accent = "Aurora";
        Theme.Use(_config.Accent); // the windows take their accent from it
        _config.Layout = new LayoutSet();
        (_config.PhoneKey, _config.DiscordId, _config.Twitch) = ("", "", "");
        if (_config.Profiles.Count < 2) _config.Profiles.Add(Profile.From(_config, "Competitive"));
        using var form = new SettingsForm(this) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false };
        form.Show();
        foreach (string page in new[] { "Appearance", "Layout", "Profiles", "Cockpit", "Phone", "Connections", "Game mode", "Behaviour", "Alerts", "Performance", "Updates and startup", "Hotkeys", "Privacy and data" })
        {
            form.Open(page);
            Application.DoEvents();
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(Path.Combine(dir, "settings-" + page + ".png"), ImageFormat.Png);
        }
        form.Close();
        PreviewTray(dir);
        PreviewHistory(dir);
    }

    /// <summary>The tray menu as it opens, with the reports and health beside it.</summary>
    void PreviewTray(string dir)
    {
        Theme.Use("Aurora");
        if (_tray.ContextMenuStrip == null) BuildMenu();
        var menu = _tray.ContextMenuStrip!;
        typeof(ToolStripDropDown).GetMethod("OnOpening", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(menu, new object[] { new System.ComponentModel.CancelEventArgs() });
        static Bitmap Draw(ToolStripDropDown d)
        {
            d.CreateControl();
            d.Size = d.GetPreferredSize(Size.Empty);
            d.PerformLayout();
            var bmp = new Bitmap(d.Width, d.Height);
            d.DrawToBitmap(bmp, new Rectangle(0, 0, d.Width, d.Height));
            return bmp;
        }
        using var main = Draw(menu);
        var sides = menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Where(i => i.Text is "Reports" or "Health" || i.Text!.StartsWith("Health")).Select(i => (i, Draw(i.DropDown))).ToList();
        using var sheet = new Bitmap(main.Width + 20 + sides.Sum(s => s.Item2.Width + 20), main.Height);
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(11, 11, 13));
            g.DrawImage(main, 0, 0);
            int x = main.Width + 20;
            foreach (var (item, side) in sides) { g.DrawImage(side, x, item.Bounds.Top); x += side.Width + 20; side.Dispose(); }
        }
        sheet.Save(Path.Combine(dir, "tray.png"), ImageFormat.Png);
    }

    /// <summary>The History window with made-up sessions: playtime, one game's trend, and a comparison.</summary>
    static void PreviewHistory(string dir)
    {
        var rnd = new Random(4);
        var records = new List<SessionRecord>();
        string[] games = { "Sample Racer", "Block Builder", "Space Trader", "Arena" };
        for (int i = 0; i < 42; i++)
        {
            int k = i % 7 < 4 ? 0 : i % 7 - 3;
            bool later = i > 26;
            float avg = (90 + k * 30) * (later ? 1.45f : 1) + rnd.Next(-8, 8);
            var r = new SessionRecord
            {
                Game = games[k], Exe = games[k], Start = new DateTime(2026, 10, 1, 20, 0, 0).AddDays(i * 1.8), Seconds = 1200 + rnd.Next(7000),
                Avg = avg, Low1 = avg * (0.5f + (float)rnd.NextDouble() * 0.2f), Low01 = avg * 0.3f, Stutters = rnd.Next(60),
                MaxCpuTemp = 74 + rnd.Next(12), MaxGpuTemp = 66 + rnd.Next(10), AvgGpuLoad = 95, PeakVramMB = 6100, Limit = "GPU",
                Cpu = "Sample CPU", Gpu = later ? "New Card" : "Old Card",
            };
            r.Smoothness = Advisor.ScoreOf(r.Avg, r.Low1, r.Stutters / (r.Seconds / 60f));
            r.Note = Advisor.Debrief(r, null);
            records.Add(r);
        }
        void Shot(Form f, string name)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-4000, -4000);
            f.ShowInTaskbar = false;
            f.Show();
            Application.DoEvents();
            using var bmp = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
#if TESTS
            Drawn?.Invoke(f, name);
#endif
        }
        using var history = new HistoryForm(records);
        Shot(history, "history-all");
        history.Select("Sample Racer");
        Shot(history, "history-game");
        using var compare = new CompareForm(records[0], records[^7]);
        Shot(compare, "history-compare");

        // Some habits for the learner to find: a forecast that is mostly wrong, a hotter card, FPS that sags.
        for (int i = 0; i < records.Count; i++)
        {
            var r = records[i];
            r.Gpu = r.Cpu = "";
            r.App = "1.8.0";
            bool slow = i % 3 == 0;
            r.Busy = slow ? new() { ["browser"] = 600 } : new();
            if (slow) { r.Avg *= 0.8f; r.Low1 *= 0.75f; }
            if (r.Game == games[0] && i > 20) r.MaxGpuTemp += 9;
            r.Forecasts = new() { ["heatsoon"] = new[] { 3, r.Game == games[0] ? 0 : 2 } };
            r.CurveSec = 300;
            r.Curve = Enumerable.Range(0, r.Seconds / 300).Select(x => (int)(r.Avg * (x > 18 ? 0.8f : 1))).ToList();
        }
        // And what the newest features look at: causes of stutter, frame rates that hold, noted changes.
        for (int i = 0; i < records.Count; i++)
        {
            var r = records[i];
            r.Limit = r.Game == games[1] ? "CPU" : "GPU";
            r.AvgGpuLoad = r.Game == games[1] ? 62 : 97;
            r.VramTotalMB = 8192;
            r.PeakVramMB = r.Game == games[2] ? 8000 : 6100;
            r.Held95 = r.Avg * 0.68f;
            if (r.Game != games[3]) continue;
            (r.Stutters, r.StutterCause, r.StutterLift, r.StutterShare) = (60, Detective.Disk, 4.2f, 45);
        }
        (int hz, Learner.Hz) = (Learner.Hz, 144);
        using var learned = new LearnedForm(true, records);
        Shot(learned, "learned");
        Learner.Hz = hz;

        var arena = records.Where(r => r.Game == games[3]).ToList();
        foreach (var r in arena.Skip(3)) (r.Avg, r.Low1) = (r.Avg * 1.9f, r.Low1 * 2.2f);
        foreach (var r in records.Skip(30)) r.Driver = "32.0.2";
        foreach (var r in records.Take(30)) r.Driver = "32.0.1";
        var noted = new List<Change>
        {
            new() { Text = "Shadows to low", Exe = games[3], Game = games[3], At = arena[3].Start.AddHours(-3) },
            new() { Text = "New case fan", At = records[10].Start.AddHours(-3) },
            new() { Text = "Texture pack", Exe = games[1], Game = games[1], At = records[^1].Start.AddHours(-3) },
        };
        using var changes = new ChangesForm("", "", records, noted);
        Shot(changes, "changes");

        // The Games window with one made-up game whose settings are a step too high.
        var textures = new SettingDef { Key = "t", Name = "Textures", Values = "Low;Medium;High;Ultra", Vram = 3, Role = "texture" };
        var set = new GameSettings(new()
        {
            (textures, "Ultra"), (new SettingDef { Key = "s", Name = "Shadows", Values = "Low;Medium;High;Ultra", Gpu = 3 }, "Ultra"), (new SettingDef { Key = "r", Name = "Reflections", Values = "Off;Low;High", Gpu = 2 }, "High"),
            (new SettingDef { Key = "f", Name = "Foliage", Values = "Low;Medium;High", Gpu = 2 }, "High"), (new SettingDef { Key = "a", Name = "Texture filtering", Values = "Off;4x;16x", Gpu = 1 }, "16x"), (new SettingDef { Key = "v", Name = "V-Sync", Values = "Off;On", Role = "vsync" }, "Off"),
        }, new() { "settings.ini" }, new DateTime(2026, 12, 20));
        var needs = new Needs { Gpu = "NVIDIA GeForce GTX 1060 or AMD Radeon RX 580", Cpu = "Intel Core i5-8400", Ram = "16 GB RAM" };
        var played = Enumerable.Range(0, 4).Select(i => new SessionRecord { Game = "Sample Racer", Exe = "racer", Start = new DateTime(2026, 12, 16 + i, 20, 0, 0), Seconds = 3000, Avg = i < 2 ? 58 : 71 + i, Low1 = 48, Limit = "GPU", AvgGpuLoad = 97, PeakVramMB = 7900, Settings = new(set.Snapshot()) { ["s"] = "Ultra", ["f"] = i < 2 ? "Low" : "High" } }).ToList();
        using var games2 = new GamesForm(new Config(), new Rig("NVIDIA GeForce RTX 3060", 8192, "", 32, 144, 2560, 1440), ("racer", ""), () => { }, new()
        {
            (new FoundGame { Name = "Sample Racer", Key = "racer", Info = new GameInfo { Name = "Sample Racer", Rec = needs } }, set),
            (new FoundGame { Name = "Block Builder", Key = "block" }, null),
            (new FoundGame { Name = "Space Trader", Key = "trader", Info = new GameInfo { Name = "Space Trader", Rec = new Needs { Gpu = "GeForce RTX 3080" } } }, null),
        }, played);
        Shot(games2, "games");
        var apps = GameList.Current.Apps;
        GamesForm.AppRow Used(string name, ObsEncoder? obs, params AppRecord[] r) => new(apps.First(a => a.Name == name), r.ToList(), obs);
        using var games3 = new GamesForm(new Config(), new Rig("NVIDIA GeForce RTX 3060", 8192, "", 32, 144, 2560, 1440), ("", ""), () => { }, new(), null, new()
        {
            Used("Blender", null, new AppRecord { Name = "Blender", Key = "blender", Kind = "3d", Start = new DateTime(2026, 12, 20, 21, 0, 0), Seconds = 5400, Gpu = 12, Cpu = 81, Fps = 58, VramPeakMB = 2100, RamPeakMB = 9800, Found = new() { ["cpu"] = 3100 } }),
            Used("OBS Studio", new ObsEncoder("obs_x264", "x264", false, @"C:\obs\basic.ini"), new AppRecord { Name = "OBS Studio", Key = "obs64", Kind = "stream", Start = new DateTime(2026, 12, 19, 20, 0, 0), Seconds = 7200, Gpu = 18, Cpu = 34, Fps = 60, RamPeakMB = 700 }),
            Used("Google Chrome", null),
        });
        Shot(games3, "games-apps");

        // A session of 25 minutes with a sync program, Java, shaders and bursts of work as the reasons for its stutters.
        var tape = new Recording { Game = "Sample Racer", Exe = "racer", Start = new DateTime(2026, 12, 19, 20, 0, 0) };
        for (int i = 0; i < 1500; i++)
        {
            bool sync = i % 190 is > 90 and < 94, pause = i % 71 == 40, own = i % 263 == 9, shaders = i % 97 == 60, burst = i % 143 == 100;
            var s = new Second { At = i, Fps = (int)(82 + 9 * Math.Sin(i / 60.0) + rnd.Next(5)), Worst = 14 + rnd.Next(5), Cpu = 42 + rnd.Next(6), Core = 78 + rnd.Next(14), Gpu = 93 + rnd.Next(6), Vram = 84 + i / 200, Ram = 61, Disk = rnd.Next(3), Driver = rnd.Next(6), Pause = rnd.Next(8), CpuClock = 5200, GpuTemp = 72 };
            s.Programs.Add(new("browser", 1.4f + (float)rnd.NextDouble(), 0));
            s.Programs.Add(new("voicechat", 0.8f, 0));
            if (sync) s.Programs.Insert(0, new("cloudsync", 11 + rnd.Next(5), 96 + rnd.Next(40)));
            if (pause) s.Pause = 110 + rnd.Next(60);
            if (shaders) s.Shaders = 60 + rnd.Next(90);
            if (burst) s.Cpu = 82 + rnd.Next(8);
            s.Own = s.Cpu - 3 - (sync ? 12 : 0);
            if (sync || pause || own || shaders || burst) (s.Stutters, s.Worst) = (1 + rnd.Next(2), 60 + rnd.Next(120));
            tape.Add(s);
        }
        var told = new SessionRecord
        {
            Game = "Sample Racer", Exe = "racer", Start = new DateTime(2026, 12, 19, 20, 0, 0), Seconds = 5400, Avg = 118, Low1 = 71, Low01 = 42, Smoothness = 72, Stutters = 96, Limit = "GPU", AvgGpuLoad = 96, MaxGpuTemp = 74, MaxCpuTemp = 78, PeakVramMB = 7400, MaxCpuClockMHz = 5200, AvgPing = 18, MaxPing = 44,
            StutterCause = Detective.Shaders, StutterLift = 5.8f, StutterShare = 46, StutterAlso = Detective.Disk, StutterAlsoShare = 19, Held95 = 82, Cpu = "Sample CPU", Gpu = "Sample Card", CurveSec = 120,
            Curve = Enumerable.Range(0, 45).Select(i => (int)(118 + 16 * Math.Sin(i / 5.0) + rnd.Next(12) - (i is 17 or 18 or 31 ? 46 : 0))).ToList(),
            Events = new() { "0:48  Loading screen ended · 21 s, left out of the stats", "4:12  Stutter · 5 frame spikes in 10 s · the game was compiling shaders", "34:40  FPS drop · 62 now · 118 average · a new part of the world was loading", "35:20  Stutter · 7 frame spikes in 10 s · loading from the disk", "35:41  Stutter · 4 frame spikes in 10 s", "35:58  Video memory full · 7.6 / 8.0 GB · lower texture quality", "36:10  Stutter · 3 frame spikes in 10 s · video memory is full", "62:30  FPS drop · 58 now · 120 average", "80:02  Loading screen ended · 9 s, left out of the stats" },
        };
        using var report = new ReportForm(told);
        report.Controls.OfType<ReportHead>().First().Point(17);
        Shot(report, "report");

        using var replay = new ReplayForm(new(), null, tape);
        Shot(replay, "replay");

        foreach (var r in records) (r.Cpu, r.Gpu, r.VramTotalMB) = ("Sample CPU", "NVIDIA GeForce GTX 1060", 6144);
        foreach (var r in records.Where(r => r.Game == games[2])) (r.PeakVramMB, r.Avg) = (6000, 52);
        using var upgrade = new UpgradeForm(Upgrades.For(records, new Rig("NVIDIA GeForce GTX 1060", 6144, "Sample CPU", 16, 144, 2560, 1440), _ => "Automatic"));
        Shot(upgrade, "upgrade");
        using var week = new WeekForm(records, records[^4].Start, "Aurora");
        Shot(week, "week");
        foreach (string theme in new[] { "Synthwave", "Daylight", "Matrix" }) { using var picture = Week.Of(records[^4].Start, records).Draw(theme); picture.Save(Path.Combine(dir, $"week-{theme}.png"), ImageFormat.Png); }

        Spread S(int mid) => new(41, mid * 0.6f, mid * 0.82f, mid, mid * 1.15f, mid * 1.4f);
        var others = new Others { Count = { ["all"] = 214, ["gpu"] = 41 }, Games = { ["Counter-Strike 2"] = (S(240), S(181)), ["Cyberpunk 2077"] = (S(88), S(54)), ["Minecraft"] = (S(160), null) } };
        others.Groups["gpu"] = new() { ["graphics"] = S(980), ["single"] = S(720), ["multi"] = S(610), ["memory"] = S(690), ["drive"] = S(840) };
        BenchResult Run(int days, int g, int one, int allCores) { var b = new BenchResult { At = new DateTime(2026, 12, 20, 19, 30, 0).AddDays(-days), Cpu = "Sample CPU", Gpu = "Sample Card", Graphics = g, Single = one, Multi = allCores, Memory = 760, Drive = 910, CopyGBs = 44, LatencyNs = 92, ReadMBs = 3300, RandomMBs = 66 }; b.Sum(); return b; }
        using var bench = new BenchForm(new Config(), "Sample CPU", "Sample Card", 32, () => "", (new() { Run(60, 640, 800, 700), Run(1, 1120, 812, 705) }, others));
        Shot(bench, "benchmark");
        var ada = Run(3, 1580, 700, 540); (ada.Gpu, ada.Cpu) = ("Another Card", "Another CPU");
        using var versus = new BenchForm(new Config(), "Sample CPU", "Sample Card", 32, () => "", (new() { Run(1, 1120, 812, 705) }, new Others()), new() { new Friend { Name = "Ada", Result = ada } });
        versus.ChooseFirst();
        Shot(versus, "benchmark-friend");

        DateTime at = new(2026, 12, 20, 21, 14, 0);
        var crash = Explain.Crash("Arena", "c0000005", "atio6axx.dll");
        var stop = Explain.Stop(0x116);
        using var problems = new ProblemsForm(new List<Problem>
        {
            new() { Id = "sensor-cpu", What = "No processor temperature: the PawnIO driver is not installed", Level = 1, First = at.AddHours(-1), Last = at, Lasting = true },
            new() { Id = "win-crash", What = "Arena crashed: " + crash.Short, Why = crash.Why, Fix = crash.Fix, Game = "Arena", Level = 1, First = at.AddMinutes(-4), Last = at.AddMinutes(-4) },
            new() { Id = "vram", What = "Video memory is full: 7.9 / 8.0 GB in use", Game = "Arena", Level = 1, First = at.AddMinutes(-50), Last = at.AddMinutes(-12), Count = 3 },
            new() { Id = "win-bsod", What = "Blue screen: " + stop.Short, Why = stop.Why, Fix = stop.Fix, Level = 2, First = at.AddDays(-1), Last = at.AddDays(-1) },
            new() { Id = "own-fps", What = "FPS cannot be measured", First = at.AddDays(-1), Last = at.AddDays(-1), Lasting = true, Solved = true },
        });
        Shot(problems, "problems");
    }

    void PreparePreview()
    {
        _config.Scale = 1.0;
        _config.Opacity = 94;
        _shown = true;
        var m = _sensors;
        m.CpuTemp = 64; m.GpuTemp = 71; m.GpuLoad = 97; m.CpuLoad = 38; m.CpuMaxThread = 82;
        m.VramUsedMB = 6200; m.VramTotalMB = 8192; m.RamUsedGB = 14.2f; m.RamTotalGB = 32;
        var rnd = new Random(3);
        m.ThreadLoads = Enumerable.Range(0, 16).Select(i => (float)(i == 3 ? 88 : 15 + rnd.NextDouble() * 55)).ToArray();
        for (int i = 0; i < _recent.Length; i++)
            _recent[i] = 6.9f + (float)(rnd.NextDouble() - 0.5) * 1.2f + (i % 97 == 40 ? 14f : 0) + (i % 211 == 7 ? 9f : 0);
        _recentN = _recent.Length;
        _recentMedian = 6.9f;
    }

    List<Bitmap> PreviewTheme(string name)
    {
        _config.Accent = name;
        EnsureFonts();
        var accent = Theme.Current.Accent;
        var shots = new List<Bitmap>();

        // Game notch.
        _inGame = false;
        _alert = null;
        var game = new List<Item>
        {
            new() { Kind = K.Spark, Color = accent },
            new() { Kind = K.BigPair, A = "FPS", B = "144", Color = Theme.Ink },
            new() { Kind = K.Pair, A = "AVG", B = "141", Color = Theme.Ink },
            new() { Kind = K.Pair, A = "1%", B = "112", Color = Theme.Ink },
            new() { Kind = K.Pair, A = "0.1%", B = "96", Color = Theme.Ink },
            new() { Kind = K.Ring, A = "87", V = 87, Color = ScoreColor(87) },
            new() { Kind = K.Sep },
            new() { Kind = K.Pair, A = "CPU", B = "64°", Color = TempColor(64, 75, 88) },
            new() { Kind = K.Pair, A = "GPU", B = "71°", Color = TempColor(71, 75, 85) },
            new() { Kind = K.Pair, A = "PING", B = "18", Color = Theme.Good },
            new() { Kind = K.Chip, A = "GPU-BOUND", Color = accent },
        };
        shots.Add(Shoot(View.Compact, game, S(32)));

        // Idle notch with music.
        shots.Add(Shoot(View.Idle, new List<Item>
        {
            new() { Kind = K.Title, A = "21:47", Color = Theme.Ink },
            new() { Kind = K.Sep },
            new() { Kind = K.Pair, A = "CPU", B = "48°", Color = TempColor(48, 75, 88) },
            new() { Kind = K.Pair, A = "GPU", B = "52°", Color = TempColor(52, 75, 85) },
            new() { Kind = K.Sep },
            new() { Kind = K.Dot, Color = accent },
            new() { Kind = K.Text, A = "Daft Punk — Contact", Color = Theme.Soft },
        }, S(28)));

        // Alert.
        _alert = new Alert("heat", "GPU running hot", "91° · check fans and airflow", Theme.Hot);
        shots.Add(Shoot(View.Alert, new List<Item>
        {
            new() { Kind = K.Dot, Color = Theme.Hot },
            new() { Kind = K.Title, A = _alert.Title, Color = Theme.Ink },
            new() { Kind = K.Text, A = _alert.Detail, Color = Theme.Soft },
        }, S(32)));
        _alert = null;

        // Wide-bar style row with meters and a throttle chip.
        shots.Add(Shoot(View.Compact, new List<Item>
        {
            new() { Kind = K.Meter, A = "CPU", B = "38%", V = 38, Color = accent },
            new() { Kind = K.Meter, A = "GPU", B = "97%", V = 97, Color = Theme.Hot },
            new() { Kind = K.Meter, A = "VRAM", B = "6.1 GB", V = 76, Color = accent },
            new() { Kind = K.Meter, A = "RAM", B = "14 GB", V = 44, Color = accent },
            new() { Kind = K.Sep },
            new() { Kind = K.Chip, A = "CPU THROTTLING", Color = Theme.Hot },
            new() { Kind = K.Chip, A = "ALL SYSTEMS GO", Color = Theme.Good },
        }, S(32)));

        // Details panel.
        _inGame = true;
        _row.Clear();
        _row.AddRange(game.Take(5));
        _view = View.Panel;
        _w = S(600);
        _h = PanelLayout(null, _w);
        shots.Add(Snapshot());
        _inGame = false;
        return shots;
    }

    Bitmap Shoot(View v, List<Item> row, float h)
    {
        _row.Clear();
        _row.AddRange(row);
        _view = v;
        _w = (float)Math.Ceiling(RowWidth(_row) + 2 * S(18) + 2 * S(Ear));
        _h = h;
        return Snapshot();
    }

    Bitmap Snapshot()
    {
        _fade = 1;
        Bitmap? shot = null;
        _capture = b => shot = (Bitmap)b.Clone();
        Render();
        _capture = null;
        return shot!;
    }

    /// <summary>Lays shots out one under another on a desktop-like backdrop.</summary>
    static Bitmap Stack(List<Bitmap> shots, string title, ThemeSpec? spec, List<string>? captions = null)
    {
        int pad = 24, gap = 18, capW = captions != null ? 110 : 0;
        int w = shots.Max(s => s.Width) + 2 * pad + capW, h = 56 + shots.Sum(s => s.Height + gap) + pad;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        bool light = spec?.Light == true;
        using (var back = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                   light ? Color.FromArgb(150, 170, 200) : Color.FromArgb(40, 46, 62),
                   light ? Color.FromArgb(205, 215, 230) : Color.FromArgb(14, 16, 22), 60f))
            g.FillRectangle(back, 0, 0, w, h);
        using var f = new Font("Segoe UI Semibold", 13f, GraphicsUnit.Pixel);
        using var fs = new Font("Segoe UI", 11.5f, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(light ? Color.FromArgb(20, 22, 28) : Color.FromArgb(230, 232, 240));
        using var dim = new SolidBrush(light ? Color.FromArgb(60, 64, 72) : Color.FromArgb(150, 155, 170));
        g.DrawString(title, f, ink, pad, 14);
        if (spec != null) g.DrawString(spec.About, fs, dim, pad, 33);
        int y = 56;
        for (int i = 0; i < shots.Count; i++)
        {
            var s = shots[i];
            if (captions != null) g.DrawString(captions[i], f, ink, pad, y + 10);
            g.DrawImage(s, pad + capW + (w - 2 * pad - capW - s.Width) / 2, y);
            y += s.Height + gap;
        }
        return bmp;
    }
    /// <summary>
    /// Pictures for the installer: <c>NotchHUD --setup-art &lt;folder&gt; &lt;icon.png&gt;</c>. One game notch per theme for
    /// the theme page, the side and corner pictures in several sizes, and themes.iss with the theme names and their
    /// descriptions in every language. Drawn by NotchHUD itself, so they always match the app.
    /// </summary>
    public static void RenderSetupArt(string dir, string iconPath)
    {
        Directory.CreateDirectory(dir);
        using var icon = new Bitmap(iconPath);
        using (var win = new NotchWindow(preview: true))
        {
            win.PreparePreview();
            win._config.Scale = 2.0;
            foreach (string name in Theme.AccentNames)
            {
                var shots = win.PreviewTheme(name);
                using var card = SetupCard(shots[0], Theme.Get(name));
                card.Save(Path.Combine(dir, "theme-" + name + ".png"), ImageFormat.Png);
                foreach (var b in shots) b.Dispose();
            }
        }
        var accent = Theme.Get("Ice").Accent;
        foreach (int pct in new[] { 100, 125, 150, 175, 200, 250 })
        {
            using (var big = SetupSide(icon, accent, 164 * pct / 100, 314 * pct / 100)) big.Save(Path.Combine(dir, $"side-{pct}.png"), ImageFormat.Png);
            int n = 55 * pct / 100;
            using var small = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, new Rectangle(0, 0, n, n));
            }
            small.Save(Path.Combine(dir, $"corner-{pct}.png"), ImageFormat.Png);
        }

        // The names in the order of the app, and what each looks like in the languages of the installer.
        var iss = new System.Text.StringBuilder();
        iss.AppendLine("; Made by NotchHUD --setup-art. Do not edit.");
        iss.AppendLine($"#define ThemeList \"{string.Join("|", Theme.AccentNames)}\"");
        iss.AppendLine("[CustomMessages]");
        foreach (var (code, setup) in new[] { ("en", "english"), ("tr", "turkish"), ("de", "german"), ("es", "spanish") })
        {
            L.Use(code);
            foreach (string name in Theme.AccentNames)
                iss.AppendLine($"{setup}.About{name}={L.T(Theme.Get(name).About)}");
        }
        L.Use("en");
        File.WriteAllText(Path.Combine(dir, "themes.iss"), iss.ToString(), new System.Text.UTF8Encoding(true));
    }

    /// <summary>A theme's game notch on a dark desktop strip, as the theme page shows it.</summary>
    static Bitmap SetupCard(Bitmap shot, ThemeSpec spec)
    {
        const int w = 920, h = 200;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var path = Shapes.Round(new RectangleF(0, 0, w - 1, h - 1), 20))
        {
            bool light = spec.Light;
            using var back = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                light ? Color.FromArgb(150, 170, 200) : Color.FromArgb(38, 44, 60), light ? Color.FromArgb(205, 215, 230) : Color.FromArgb(14, 16, 22), 70f);
            g.FillPath(back, path);
            using var glow = new System.Drawing.Drawing2D.PathGradientBrush(new[] { new PointF(w / 2f - 380, -60), new PointF(w / 2f + 380, -60), new PointF(w / 2f, 230) })
            { CenterColor = Color.FromArgb(light ? 0 : 60, spec.Accent), SurroundColors = new[] { Color.Transparent } };
            g.SetClip(path);
            g.FillRectangle(glow, 0, 0, w, h);
            g.ResetClip();
            using var edge = new Pen(Color.FromArgb(58, 58, 66), 2);
            g.DrawPath(edge, path);
        }
        float k = Math.Min(1f, Math.Min((w - 60f) / shot.Width, (h - 40f) / shot.Height));
        float sw = shot.Width * k, sh = shot.Height * k;
        g.DrawImage(shot, (w - sw) / 2, (h - sh) / 2, sw, sh);
        return bmp;
    }

    /// <summary>The tall picture on the first and last page: a notch at the top, the icon and the name.</summary>
    static Bitmap SetupSide(Bitmap icon, Color accent, int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        float u = w / 164f;
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var back = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(24, 26, 34), Color.FromArgb(10, 10, 13), 90f))
            g.FillRectangle(back, 0, 0, w, h);
        using (var glow = new PathGradientBrush(new[] { new PointF(-w * .6f, -10 * u), new PointF(w * 1.6f, -10 * u), new PointF(w / 2f, h * .62f) })
               { CenterColor = Color.FromArgb(70, accent), SurroundColors = new[] { Color.Transparent } })
            g.FillRectangle(glow, 0, 0, w, h);
        // The notch hanging from the top edge.
        var notch = new RectangleF(w / 2f - 50 * u, -14 * u, 100 * u, 34 * u);
        using (var path = Shapes.Round(notch, 12 * u))
        {
            using var body = new SolidBrush(Color.FromArgb(4, 5, 8));
            g.FillPath(body, path);
            using var rim = new Pen(Color.FromArgb(160, accent), 1.2f * u);
            g.DrawPath(rim, path);
        }
        using (var dot = new SolidBrush(accent)) g.FillEllipse(dot, notch.Left + 14 * u, 6.5f * u, 5 * u, 5 * u);
        using (var bar = new SolidBrush(Color.FromArgb(200, 230, 232, 240)))
        {
            g.FillRectangle(bar, notch.Left + 26 * u, 7.5f * u, 30 * u, 3 * u);
            g.FillRectangle(bar, notch.Left + 62 * u, 7.5f * u, 22 * u, 3 * u);
        }
        float s = 92 * u;
        g.DrawImage(icon, (w - s) / 2, h * .36f - s / 2, s, s);
        using var title = new Font("Segoe UI Semibold", 17 * u, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Color.FromArgb(236, 238, 244));
        using var centre = new StringFormat { Alignment = StringAlignment.Center };
        g.DrawString("NotchHUD", title, ink, new RectangleF(0, h * .58f, w, 30 * u), centre);
        using var accentBar = new SolidBrush(accent);
        g.FillRectangle(accentBar, w / 2f - 14 * u, h * .58f + 34 * u, 28 * u, 2 * u);
        return bmp;
    }
}
