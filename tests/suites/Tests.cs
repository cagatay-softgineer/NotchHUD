using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace NotchHUD;
static class TestsMain
{
    static int ok, bad;
    public static void Is(bool c, string what)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + what);
        }
    }

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [STAThread]
    internal static int Main(string[] a)
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Directory.CreateDirectory(Log.Folder);
        string F(string n) => Path.Combine(Log.Folder, n);
        if (!Log.Folder.Contains("NotchHUD-tests"))
        {
            Console.WriteLine("WRONG FOLDER");
            return 9;
        }

        foreach (var f in Directory.GetFiles(Log.Folder))
            File.Delete(f);
        // --- hardware names
        void Cpu(string n, float lim, string fam, bool cur = false)
        {
            var p = Hardware.Cpu(n, float.NaN);
            Is(p.Limit == lim && (p.Known?.Family ?? "").Contains(fam) && (p.Known?.Current ?? false) == cur, $"cpu {n}: {p.Describe()}");
        }

        Cpu("AMD Ryzen 7 9800X3D", 95, "Granite", true);
        Cpu("AMD Ryzen 7 9800X3D 8-Core Processor", 95, "Granite", true);
        Cpu("AMD Ryzen 7 7800X3D", 89, "3D V-Cache");
        Cpu("AMD Ryzen 5 7600X", 95, "Raphael");
        Cpu("AMD Ryzen 5 7600 6-Core Processor", 95, "Raphael");
        Cpu("AMD Ryzen 7 5800X3D", 90, "Vermeer");
        Cpu("AMD Ryzen 5 5600X", 95, "Zen 3");
        Cpu("AMD Ryzen 9 5900HX with Radeon Graphics", 105, "Zen 3 laptop");
        Cpu("AMD Ryzen 7 5800H with Radeon Graphics", 105, "Zen 3 laptop");
        Cpu("AMD Ryzen 9 9955HX3D 16-Core Processor", 100, "Fire Range", true);
        Cpu("AMD Ryzen AI 9 HX 370 w/ Radeon 890M", 100, "Strix Point", true);
        Cpu("AMD RYZEN AI MAX+ 395 w/ Radeon 8060S", 100, "Halo", true);
        Cpu("AMD Ryzen 7 8845HS w/ Radeon 780M Graphics", 100, "Zen 4 laptop");
        Cpu("AMD Ryzen 7 8700G w/ Radeon 780M Graphics", 95, "Phoenix desktop");
        Cpu("AMD Ryzen 9 7945HX with Radeon Graphics", 100, "Zen 4 laptop");
        Cpu("AMD Ryzen Threadripper 9980X 64-Cores", 95, "Shimada", true);
        Cpu("AMD Ryzen 5 3600 6-Core Processor", 95, "Zen 2");
        Cpu("AMD Ryzen 7 7735HS with Radeon Graphics", 95, "Zen 3+");
        Cpu("AMD Ryzen 7 4800H with Radeon Graphics", 105, "Zen 2");
        Cpu("Intel Core Ultra 9 285K", 105, "Arrow", true);
        Cpu("Intel(R) Core(TM) Ultra 9 285K", 105, "Arrow", true);
        Cpu("Intel(R) Core(TM) Ultra 7 258V", 100, "Lunar");
        Cpu("Intel(R) Core(TM) Ultra 7 155H", 110, "Meteor");
        Cpu("Intel(R) Core(TM) Ultra X9 388H", 100, "Panther", true);
        Cpu("Intel(R) Core(TM) Ultra 7 358H", 100, "Panther", true);
        Cpu("Intel Core i9-14900K", 100, "Refresh");
        Cpu("12th Gen Intel(R) Core(TM) i7-12700H", 100, "Alder");
        Cpu("Intel Core i7-8750H", 100, "Coffee");
        Cpu("Some Future CPU", 0, "");
        var rep = Hardware.Cpu("Intel Core Ultra 9 285K", 100);
        Is(rep.Limit == 100 && rep.LimitSource == "from the processor", "reported limit wins");
        Is(Hardware.Cpu("Intel Core Ultra 9 285K", 300).Limit == 105, "absurd reported limit ignored");
        void Gpu(string n, float lim, string fam, bool legacy = false)
        {
            var p = Hardware.Gpu(n, float.NaN);
            Is(p.Limit == lim && (p.Known?.Family ?? "").StartsWith(fam) && (p.Known?.LegacyDriver ?? false) == legacy && (fam == "" || p.Known != null), $"gpu {n}: {p.Describe()}");
        }

        Gpu("Radeon RX 570 Series", 0, "Polaris", true);
        Gpu("NVIDIA GeForce RTX 5090", 90, "Blackwell");
        Gpu("NVIDIA GeForce RTX 5070 Ti", 88, "Blackwell");
        Gpu("NVIDIA GeForce RTX 5070", 85, "Blackwell");
        Gpu("NVIDIA GeForce RTX 5060 Ti", 87, "Blackwell");
        Gpu("NVIDIA GeForce RTX 5060", 89, "Blackwell");
        Gpu("NVIDIA GeForce RTX 5070 Ti Laptop GPU", 0, "Blackwell laptop");
        Gpu("NVIDIA GeForce RTX 3060 Laptop GPU", 0, "Ampere laptop");
        Gpu("NVIDIA GeForce RTX 4080 SUPER", 90, "Ada");
        Gpu("NVIDIA GeForce RTX 3090 Ti", 92, "Ampere");
        Gpu("NVIDIA GeForce GTX 1660 Ti", 0, "Turing");
        Gpu("AMD Radeon RX 9070 XT", 0, "RDNA 4");
        Gpu("AMD Radeon RX 5700 XT", 0, "RDNA 1");
        Gpu("AMD Radeon RX 7800 XT", 0, "RDNA 3");
        Gpu("Radeon RX Vega", 0, "Vega", true);
        Gpu("Intel(R) Arc(TM) B580 Graphics", 0, "Battlemage");
        Gpu("Intel(R) Arc(TM) A770 Graphics", 0, "Alchemist");
        Gpu("NVIDIA GeForce RTX 6090", 0, "");
        foreach (var n in new[]
        {
            "AMD Radeon(TM) Graphics",
            "AMD Radeon Graphics",
            "AMD Radeon(TM) 890M Graphics",
            "AMD Radeon 780M Graphics",
            "AMD Radeon(TM) 8060S Graphics",
            "AMD Radeon 890M",
            "AMD Radeon(TM) Vega 8 Graphics",
            "AMD Radeon(TM) R7 Graphics",
            "AMD Radeon RX Vega 11 Graphics",
            "Intel(R) UHD Graphics 770",
            "Intel(R) Iris(R) Xe Graphics",
            "Intel(R) Graphics",
            "Intel(R) Arc(TM) Graphics",
            "Intel(R) Arc(TM) 140V GPU (16GB)",
            "Intel(R) Arc(TM) 140T GPU",
            "Intel(R) Arc(TM) B390 GPU"
        }

        )
            Is(Hardware.IsIntegrated(n), "integrated: " + n);
        foreach (var n in new[]
        {
            "Radeon RX 570 Series",
            "AMD Radeon RX 9070 XT",
            "AMD Radeon RX 6600M",
            "Intel(R) Arc(TM) B580 Graphics",
            "Intel(R) Arc(TM) A770 Graphics",
            "Intel(R) Arc(TM) A370M Graphics",
            "NVIDIA GeForce RTX 5090",
            "AMD Radeon VII",
            "Intel(R) Arc(TM) Pro B50 Graphics",
            "Radeon RX Vega"
        }

        )
            Is(!Hardware.IsIntegrated(n), "discrete: " + n);
        // --- hardware list updates
        string shipped = File.ReadAllText(a[0]);
        Is(!HardwareList.Accept(shipped), "same date is not newer");
        Is(!HardwareList.Accept("{}"), "empty refused");
        Is(!HardwareList.Accept("<html>404"), "html refused");
        Is(!HardwareList.Accept(shipped.Replace("2026-12-26", "zzz")), "bad date refused");
        string newer = shipped.Replace("\"2026-12-26\"", "\"2027-02-01\"").Replace("\"cpu\": [", "\"cpu\": [ {\"match\":\"Future CPU\",\"family\":\"Zen 6\",\"year\":2027,\"limit\":95,\"current\":true},{\"match\":\"Silly\",\"family\":\"x\",\"limit\":999},{\"match\":\"(((\",\"family\":\"broken\"},");
        Is(HardwareList.Accept(newer), "newer accepted");
        Cpu("Some Future CPU", 95, "Zen 6", true);
        Cpu("Silly", 0, "x");
        Is(File.Exists(F("hardware.json")), "list saved");
        // --- safe files
        SafeFile.Write(F("t.json"), "[1]");
        SafeFile.Write(F("t.json"), "[1,2]");
        File.WriteAllText(F("t.json"), "[1,");
        Is(SafeFile.Read<List<int>>(F("t.json"))?.Count == 1, "falls back to bak");
        Is(File.Exists(F("t.json.damaged")), "damaged kept");
        // --- config
        var c = Config.Load();
        c.CpuHot = 91;
        c.Hotkeys["bench"] = "";
        c.Save();
        Is(!File.Exists(F("config.json")) || !File.ReadAllText(F("config.json")).Contains("91"), "save waits");
        c.Flush();
        Is(Config.Load().CpuHot == 91 && Hotkeys.For(Config.Load(), "bench") == "", "flush writes and loads");
        File.Copy(Path.Combine(a[1], "config.json"), F("config.json"), true);
        var real = Config.Load();
        Is(real.Accent == "Cyberpunk" && real.Wide, "real config loads");
        foreach (Surface s in Enum.GetValues<Surface>())
            Is(real.Layout.Get(s).Count == new LayoutSet().Get(s).Count, "new modules appear in old layout " + s);
        Is(real.Layout.Get(Surface.Idle).Where(x => x.Id is "net" or "battery").All(x => !x.On), "new modules start off");
        // --- hotkeys
        Is(Hotkeys.TryParse("Ctrl+Alt+F9", out _, out var k) && k == Keys.F9, "parse");
        Is(!Hotkeys.TryParse("F9", out _, out _) || Hotkeys.Describe(Keys.F9) == null, "bare key");
        Is(Hotkeys.Describe(Keys.Control | Keys.Shift | Keys.K) == "Ctrl+Shift+K", "describe: " + Hotkeys.Describe(Keys.Control | Keys.Shift | Keys.K));
        Is(Hotkeys.Describe(Keys.Control | Keys.ControlKey) == null, "modifier only");
        foreach (var cmd in Hotkeys.Commands)
            Is(Hotkeys.TryParse(cmd.Default, out var mm, out var kk) && Hotkeys.Describe(kk | ((mm & 1) != 0 ? Keys.Alt : 0) | ((mm & 2) != 0 ? Keys.Control : 0)) == cmd.Default, "roundtrip " + cmd.Id);
        using (var w1 = new Form())
        using (var w2 = new Form())
        {
            var c1 = new Config
            {
                Layout = new()
            };
            foreach (var cmd in Hotkeys.Commands)
                c1.Hotkeys[cmd.Id] = "";
            c1.Hotkeys["show"] = "Ctrl+Alt+Shift+F6";
            var h1 = new Hotkeys(w1.Handle, c1);
            var h2 = new Hotkeys(w2.Handle, c1);
            h1.Register();
            h2.Register();
            Is(!h1.Taken("show") && h2.Taken("show"), "taken detected");
            h1.Release();
            h2.Register();
            Is(!h2.Taken("show"), "free after release");
            h2.Release();
        }

        // --- real history
        File.Copy(Path.Combine(a[1], "history.json"), F("history.json"), true);
        var oldRecs = JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(F("history.json")))!;
        var hist = History.All();
        Is(hist.Count == oldRecs.Count, "all records load");
        var ss = hist.Where(r => r.Kind == "session").ToList();
        Console.WriteLine($"smoothness old: zero {oldRecs.Count(r => r.Smoothness == 0)}, >=55 {oldRecs.Count(r => r.Smoothness >= 55)} | new: zero {hist.Count(r => r.Smoothness == 0)}, >=55 {hist.Count(r => r.Smoothness >= 55)}, >=80 {hist.Count(r => r.Smoothness >= 80)}, median {ss.Select(r => r.Smoothness).OrderBy(x => x).ElementAt(ss.Count / 2)}");
        foreach (var r in hist)
            if (r.Note.StartsWith("Smooth ") || r.Note.StartsWith("Rough ") || r.Note.StartsWith("Mostly smooth "))
                Is(r.Note.StartsWith(Advisor.Quality(r.Smoothness) + " "), "note word matches score");
        for (int i = 0; i < hist.Count; i++)
            Is(hist[i].Avg == oldRecs[i].Avg && hist[i].Seconds == oldRecs[i].Seconds, "numbers untouched");
        string csv = HistoryForm.Csv(hist);
        File.WriteAllText(F("out.csv"), csv);
        Is(HistoryForm.Csv(new[] { new SessionRecord { Game = "=cmd|x,\"y\"" } }).Contains("\"'=cmd|x,\"\"y\"\"\""), "csv escaping");
        // --- recovery
        var run = new SessionRecord
        {
            Game = "G",
            Exe = "g",
            Start = new DateTime(2026, 12, 25, 1, 0, 0),
            Seconds = 600,
            Avg = 100,
            Low1 = 60,
            Note = "Smooth session at 100 FPS."
        };
        History.SaveUnfinished(run);
        int n0 = hist.Count;
        var rec = History.RecoverUnfinished();
        Is(rec is { CutShort: true } && hist.Count == n0 + 1 && !File.Exists(F("session.json")), "recovered once");
        Is(History.RecoverUnfinished() == null, "not twice");
        History.SaveUnfinished(run);
        Is(History.RecoverUnfinished() == null && hist.Count == n0 + 1, "already recorded is dropped");
        History.SaveUnfinished(run);
        File.WriteAllText(F("session.json"), "{\"Game\":");
        Is(true, "");
        History.RecoverUnfinished();
        Is(!File.Exists(F("session.json")), "damaged unfinished session cleaned");
        // --- hardware change
        var hc = new Config
        {
            Layout = new()
        };
        Is(Hardware.NoticeChange(hc, "CPU A", "GPU A") == null, "first start silent");
        Is(Hardware.NoticeChange(hc, "CPU A", "AMD Radeon(TM) Graphics") == null && hc.LastGpu == "GPU A", "sleeping laptop gpu is no change");
        Is(Hardware.NoticeChange(hc, "CPU A", "") == null, "missing gpu is no change");
        Is(Hardware.NoticeChange(hc, "CPU A", "GPU B") == "GPU B" && hist[0].Gpu == "GPU A", "change noticed and stamped");
        Is(Hardware.NoticeChange(hc, "CPU A", "GPU B") == null, "only once");
        var top = hist.Where(r => r.Kind == "session" && r.Seconds >= 120).GroupBy(r => r.Exe).OrderByDescending(g => g.Count()).First().Key;
        Is(History.BaselineFor(top) != null, "baseline");
        (History.CpuNow, History.GpuNow) = ("CPU A", "GPU B");
        Is(History.BaselineFor(top) == null, "baseline starts afresh on new card");
        (History.CpuNow, History.GpuNow) = ("CPU A", "GPU A");
        Is(History.BaselineFor(top) != null, "and is back on the old");
        History.Remove(new[] { rec! });
        Is(History.All().Count == n0, "delete");
        Is(JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(F("history.json")))!.Count == n0, "delete saved");
        // --- processes
        var mine = Processes.All();
        int real0 = Process.GetProcesses().Length;
        Is(Math.Abs(mine.Count + 1 - real0) <= 6, $"process count {mine.Count} vs {real0}");
        using (var me = Process.GetCurrentProcess())
        {
            var e = mine.First(x => x.Pid == me.Id);
            Is(e.Name == me.ProcessName && e.WorkingSet > 1e6 && e.Cpu.TotalMilliseconds > 50, $"own entry {e}");
        }

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
            Processes.All();
        double tn = sw.Elapsed.TotalMilliseconds / 20;
        sw.Restart();
        for (int i = 0; i < 20; i++)
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        _ = p.TotalProcessorTime;
                    }
                    catch
                    {
                    }

                    _ = p.ProcessName;
                }

        Console.WriteLine($"process scan: {tn:0.00} ms, old way {sw.Elapsed.TotalMilliseconds / 20:0.00} ms");
        NotchWindow.UiTests(Is, F);
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}

sealed partial class NotchWindow
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern IntPtr SendMsg(IntPtr h, int m, IntPtr w, IntPtr l);
    public static void UiTests(Action<bool, string> Is, Func<string, string> F)
    {
        var win = new NotchWindow(preview: true);
        _ = win.Handle;
        win._config.Alerts = true;
        win._config.CheckUpdates = false;
        // keyboard layout switch (crashed 1.6.1 with CultureNotFoundException)
        Exception? caught = null;
        ThreadExceptionEventHandler h = (_, e) => caught = e.Exception;
        Application.ThreadException += h;
        using (var f = new Form())
        {
            var box = new TextBox();
            f.Controls.Add(box);
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-3000, -3000);
            f.ShowInTaskbar = false;
            f.Show();
            foreach (int l in new[]
            {
                0x041F041F,
                0x04090409
            }

            )
            {
                SendMsg(f.Handle, 0x51, IntPtr.Zero, (IntPtr)l);
                SendMsg(box.Handle, 0x51, IntPtr.Zero, (IntPtr)l);
                SendMsg(win.Handle, 0x51, IntPtr.Zero, (IntPtr)l);
            }

            Application.DoEvents();
        }

        Is(caught == null, "layout switch: " + caught?.Message);
        Is(1.5f.ToString("0.0") == "1.5", "numbers keep the dot");
        // command.txt
        bool closed = false;
        win.FormClosed += (_, _) => closed = true;
        void Ticks(int n)
        {
            for (int i = 0; i < n; i++)
                win.Tick();
        }

        File.WriteAllText(QuitFlag, "pannel");
        Ticks(5);
        Is(!closed && !File.Exists(QuitFlag), "typo does not close");
        Is(File.ReadAllText(F("log.txt")).Contains("unknown command in command.txt: pannel"), "typo logged");
        using (var hold = new FileStream(QuitFlag, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            hold.WriteByte((byte)'q');
            hold.Flush();
            Ticks(5);
            Is(!closed, "file still being written does not close");
        }

        File.Delete(QuitFlag);
        // notify.txt
        File.WriteAllText(NotifyFile, "Trainer|God mode on\n");
        Ticks(5);
        Is(win._alert != null && !File.Exists(NotifyFile) && !File.Exists(NotifyFile + ".read"), "notify shown: " + win._alert?.Title);
        using (var hold = new FileStream(NotifyFile, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Ticks(5);
        }

        Is(File.Exists(NotifyFile), "locked notify kept");
        Ticks(5);
        Is(!File.Exists(NotifyFile), "then taken");
        // alerts
        var m = win._sensors;
        m.CpuTemp = 60;
        m.GpuTemp = 60;
        m.GpuLoad = 97;
        m.CpuLoad = 30;
        m.CpuMaxThread = 50;
        m.VramUsedMB = 1000;
        m.VramTotalMB = 4096;
        List<(int s, string key, bool quiet)> Sim(Func<int, float> temp, int secs, Func<int, int>? stut = null, Func<int, int>? fz = null)
        {
            var ad = new Advisor();
            var l = new List<(int, string, bool)>();
            int tot = 0;
            for (int s = 0; s < secs; s++)
            {
                m.CpuTemp = temp(s);
                var st = new FrameStats
                {
                    Current = 100,
                    Average = 100,
                    Low1 = 60,
                    Low01 = 40,
                    FramesLastSec = 100,
                    Samples = 9000,
                    MedianMs = 10,
                    Stutters10s = stut?.Invoke(s) ?? 0,
                    FreezeSeq = fz?.Invoke(s) ?? 0,
                    LastFreezeMs = 1200
                };
                if (ad.Update(st, m, s * 1000L + 60000, null)is { } al)
                    l.Add((s, al.Key, al.Quiet));
            }

            return l;
        }

        m.Cpu = Hardware.Cpu("AMD Ryzen 7 9800X3D", float.NaN);
        Is(m.CpuHotAt == 90 && m.CpuLimit == 95, "9800X3D hot at 90");
        var plateau = Sim(s => 60 + 25 * (1 - MathF.Exp(-s / 25f)), 240);
        var climb = Sim(s => Math.Min(94, 60 + s * 0.25f), 240);
        Console.WriteLine("levels off at 85: " + string.Join(" ", plateau) + " | climbs steadily: " + string.Join(" ", climb));
        Is(!plateau.Any(x => x.key.Contains("heat")), "no heat warning when it levels off");
        Is(climb.Count > 0, "steady climb warns");
        m.Cpu = Hardware.Cpu("AMD Ryzen 7 7800X3D", float.NaN);
        Is(m.CpuHotAt == 84, "7800X3D hot at 84");
        // shortcut boxes in Settings
        win._config.Hotkeys.Clear();
        win._hotkeys = new Hotkeys(win.Handle, win._config);
        var sf = new SettingsForm(win);
        sf.StartPosition = FormStartPosition.Manual;
        sf.Location = new Point(-4000, -4000);
        sf.ShowInTaskbar = false;
        sf.Show();
        typeof(SettingsForm).GetMethod("ShowPage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(sf, new object[] { "Advanced" });
        Application.DoEvents();
        List<HotkeyBox> Boxes()
        {
            var l = new List<HotkeyBox>();
            void Walk(Control c)
            {
                foreach (Control x in c.Controls)
                {
                    if (x is HotkeyBox b)
                        l.Add(b);
                    Walk(x);
                }
            }

            Walk(sf);
            return l.OrderBy(b => b.Top).ToList();
        }

        void Press(int i, Keys k)
        {
            var b = Boxes()[i];
            b.Focus();
            var msg = new Message
            {
                HWnd = b.Handle,
                Msg = 0x100
            };
            typeof(HotkeyBox).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(b, new object[] { msg, k });
            for (int n = 0; n < 5; n++)
                Application.DoEvents();
        }

        Is(Boxes().Count == Hotkeys.Commands.Length, "a box for every shortcut");
        Press(0, Keys.Control | Keys.Shift | Keys.F5);
        Is(Hotkeys.For(win._config, "profile") == "Ctrl+Shift+F5" && Boxes()[0].Text == "Ctrl+Shift+F5", "new keys saved and shown: " + Boxes()[0].Text);
        Press(1, Keys.Control | Keys.Shift | Keys.F5);
        Is(Hotkeys.For(win._config, "wide") == "Ctrl+Shift+F5" && Hotkeys.For(win._config, "profile") == "", "keys move to the new command");
        Press(2, Keys.Back);
        Is(Hotkeys.For(win._config, "show") == "" && Boxes()[2].Text == "none", "removed");
        Press(3, Keys.K);
        Is(Hotkeys.For(win._config, "bench") == "Ctrl+Alt+F10", "letter alone refused");
        Press(3, Keys.Escape);
        Press(1, Keys.Control | Keys.Alt | Keys.F8);
        Is(!win._config.Hotkeys.ContainsKey("wide"), "default is not stored");
        sf.Close();
        win._hotkeys.Release();
        win.Dispose();
        Application.ThreadException -= h;
    }
}
