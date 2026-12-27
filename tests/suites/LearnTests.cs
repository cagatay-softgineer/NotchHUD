using System.Text.Json;
using System.Reflection;

namespace NotchHUD;
static class LearnTestsMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    static List<SessionRecord> Mk(int n, Func<int, float> fps, Action<int, SessionRecord>? more = null)
    {
        var l = new List<SessionRecord>();
        for (int k = 0; k < n; k++)
        {
            var r = new SessionRecord
            {
                Game = "G",
                Exe = "g",
                Start = new DateTime(2026, 1, 1, 20, 0, 0).AddDays(k),
                Seconds = 2400,
                Avg = fps(k),
                Low1 = fps(k) * .6f,
                MaxGpuTemp = 66,
                MaxCpuTemp = 75,
                Stutters = 20,
                App = "3.0.0",
                Busy = new(),
                Forecasts = new()
            };
            more?.Invoke(k, r);
            l.Add(r);
        }

        return l;
    }

    static void Put(List<SessionRecord> l)
    {
        History.Remove(History.All().ToList());
        foreach (var r in l)
            History.All().Add(r);
        Learner.StudyNow(History.Snapshot());
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        var hist = History.All();
        var rnd = new Random(1);
        float J(float f) => f * (1 + (float)(rnd.NextDouble() - .5) * .1f);
        // normal range
        Put(new());
        Is(Learner.For("g", "G").Base == null, "nothing known, no base");
        Is(Learner.Lessons(new()).Count == 0, "empty history, no lessons");
        Put(Mk(1, _ => 100));
        var b1 = Learner.For("g", "G").Base!;
        Is(b1.Lo is> 50 and < 85 && b1.Hi > 115, "one session: wide range " + b1.Lo + "-" + b1.Hi);
        Put(Mk(24, _ => J(100)));
        var b = Learner.For("G", "G").Base!;
        Is(b.Lo > 78 && b.Hi < 125 && b.Avg is> 95 and < 105, $"steady game: narrow range {b.Lo:0}-{b.Hi:0}");
        Put(Mk(24, k => k < 12 ? J(100) : J(200)));
        Is(Learner.For("g", "G").Base!.Avg > 180, "follows a new normal");
        // modpacks share a key
        Put(Mk(10, _ => J(100)).Concat(Mk(10, _ => J(300), (k, r) =>
        {
            r.Game = "Other pack";
            r.Start = r.Start.AddHours(1);
        })).ToList());
        Is(Learner.For("g", "G").Base!.Avg < 120 && Learner.For("g", "Other pack").Base!.Avg > 250, "each pack has its own normal");
        Is(Learner.For("g", "Brand new pack").Base != null, "a new pack starts from the game");
        // parts
        Put(Mk(8, _ => J(100), (k, r) =>
        {
            r.Cpu = "C";
            r.Gpu = "Old";
        }));
        (History.CpuNow, History.GpuNow) = ("C", "New");
        Is(Learner.For("g", "G").Base == null, "a new card starts afresh");
        Is(Learner.Lessons(History.All()).Count == 0, "no lessons from the old card");
        (History.CpuNow, History.GpuNow) = ("", "");
        // unlearning
        Put(Mk(12, k => k < 6 ? 100 : 50));
        History.All().RemoveAll(r => r.Avg < 80);
        Is(Learner.For("g", "G").Base!.Avg == 100, "deleting sessions unlearns them");
        // switch
        Learner.Enabled = false;
        Is(Learner.For("g", "G").Base is { Lo: 0 } && Learner.For("g", "G").StutterAlarm == 3 && Learner.For("g", "G").Forecasts.Count == 0, "off: plain rules");
        Is(!Learner.PowerLimitIsNormal, "off: power alerts back");
        Learner.Enabled = true;
        // stutter threshold
        Is(Learner.AlarmFor(-1) == 3 && Learner.AlarmFor(0) == 3 && Learner.AlarmFor(2) == 3 && Learner.AlarmFor(12) == 6 && Learner.AlarmFor(500) == 12, "stutter alarm levels");
        // fade
        SessionRecord Long(int k, float late) => new()
        {
            Game = "G",
            Exe = "g",
            Start = new DateTime(2026, 1, 1).AddDays(k),
            Seconds = 10800,
            Avg = 100,
            Low1 = 60,
            CurveSec = 180,
            Curve = Enumerable.Range(0, 60).Select(i => (int)J(i * 3 >= 90 ? late : 100)).ToList()
        };
        var fd = Learner.FadeOf(Enumerable.Range(0, 5).Select(k => Long(k, 80)).ToList());
        Is(fd.Min == 90 && fd.Loss is> 15 and < 25, "fade found at " + fd);
        Is(Learner.FadeOf(Enumerable.Range(0, 5).Select(k => Long(k, 100)).ToList()).Min == 0, "no fade when steady");
        Is(Learner.FadeOf(Enumerable.Range(0, 5).Select(k => Long(k, k == 0 ? 60 : 100)).ToList()).Min == 0, "one bad evening is no fade");
        Is(Learner.FadeOf(new() { Long(0, 80), Long(1, 80) }).Min == 0, "two sessions are too few");
        // curve
        var(pts, sec) = NotchWindow.Shrink(Enumerable.Range(0, 239).Select(i => (float)i).ToList(), 10, 60);
        Is(pts.Count == 60 && sec == 40 && pts[0] == 2, "curve shrinks " + pts.Count + " " + sec);
        Is(NotchWindow.Shrink(new(), 5, 60).points.Count == 0, "empty curve");
        // old and new records on disk
        string json = JsonSerializer.Serialize(Mk(1, _ => 100));
        Is(!json.Contains("\"Curve\":null"), "nulls stay out");
        Is(JsonSerializer.Deserialize<List<SessionRecord>>("[{\"Game\":\"x\",\"Avg\":5}]")![0].Forecasts == null, "old record reads");
        var odd = Mk(5, _ => 100, (k, r) =>
        {
            r.Events = null !;
            r.Busy = null;
            r.Forecasts = null;
        });
        Learner.Lessons(odd);
        Is(true, "");
        // live: forecasts are scored, muted when wrong, back when right
        var win = (Sensors)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Sensors));
        using var s0 = new Sensors();
        var m = s0;
        m.CpuTemp = 60;
        m.GpuTemp = 60;
        m.GpuLoad = 97;
        m.CpuLoad = 30;
        m.CpuMaxThread = 50;
        m.VramTotalMB = 4096;
        m.VramUsedMB = 1000;
        m.Cpu = Hardware.Cpu("AMD Ryzen 7 9800X3D", float.NaN);
        (Advisor ad, List<Alert> al) Run(Knowledge? k, Func<int, float> vram, int secs, int stut = 0, Hist? h = null)
        {
            var ad = new Advisor();
            ad.Reset();
            if (k != null)
            {
                ad.Know = k;
                ad.Base = k.Base;
            }

            var l = new List<Alert>();
            for (int s = 0; s < secs; s++)
            {
                m.VramUsedMB = vram(s);
                var st = new FrameStats
                {
                    Current = 100,
                    Average = 100,
                    Low1 = 60,
                    Low01 = 40,
                    FramesLastSec = 100,
                    Samples = 9000,
                    MedianMs = 10,
                    Stutters10s = stut
                };
                if (ad.Update(st, m, s * 1000L + 60000, h)is { } x)
                    l.Add(x);
            }

            m.VramUsedMB = 1000;
            return (ad, l);
        }

        float Wrong(int s) => Math.Min(3700, 2500 + s * 5f);
        float Right(int s) => Math.Min(4050, 2500 + s * 5f);
        var w = Run(null, Wrong, 600);
        Is(w.al.Any(x => x.Key == "vramsoon" && !x.Quiet), "unknown game: forecast pops up");
        Is(w.ad.Forecasts.TryGetValue("vramsoon", out var f) && f[0] == 1 && f[1] == 0, "scored wrong " + string.Join(",", w.ad.Forecasts.Select(x => x.Key + x.Value[0] + x.Value[1])));
        var g = Run(null, Right, 600);
        Is(g.ad.Forecasts.TryGetValue("vramsoon", out f) && f[0] == 1 && f[1] == 1, "scored right");
        Put(Mk(6, _ => 100, (k, r) => r.Forecasts = new() { ["vramsoon"] = new[] { 3, 0 } }));
        var know = Learner.For("g", "G");
        var q = Run(know, Wrong, 600);
        Is(q.al.Any(x => x.Key == "vramsoon") && q.al.Where(x => x.Key == "vramsoon").All(x => x.Quiet), "wrong in the past: timeline only");
        Is(q.ad.Forecasts["vramsoon"][0] == 1, "still scored while muted");
        var full = Run(know, Right, 600);
        Is(full.al.Any(x => x.Key == "vram" && !x.Quiet), "really full still pops up");
        int back = 0;
        var l2 = Mk(6, _ => 100, (k, r) => r.Forecasts = new() { ["vramsoon"] = new[] { 3, 0 } });
        while (back < 40)
        {
            Put(l2);
            if (!Learner.For("g", "G").Forecasts["vramsoon"].Muted())
                break;
            back++;
            var r = Mk(1, _ => 100)[0];
            r.Start = r.Start.AddDays(100 + back);
            r.Forecasts = new()
            {
                ["vramsoon"] = new[]
                {
                    2,
                    2
                }
            };
            l2.Add(r);
        }

        Is(back is >= 1 and <= 6, $"back after {back} sessions of being right");
        Put(Mk(2, _ => 100, (k, r) => r.Forecasts = new() { ["vramsoon"] = new[] { 1, 0 } }));
        Is(!Learner.For("g", "G").Forecasts["vramsoon"].Muted(), "two misses do not mute");
        // stutters
        Put(Mk(6, _ => 100, (k, r) => r.Stutters = 480));
        know = Learner.For("g", "G");
        Is(know.StutterAlarm == 6, "12 a minute normal");
        Is(Run(know, _ => 1000, 60, 4).al is { Count: > 0 } sl && sl.All(x => x.Key != "stutter" || x.Quiet), "usual stutters stay quiet");
        Is(Run(know, _ => 1000, 60, 8).al.Any(x => x.Key == "stutter" && !x.Quiet), "more than usual pops up");
        Is(Run(null, _ => 1000, 60, 4).al.Any(x => x.Key == "stutter" && !x.Quiet), "unknown game as before");
        // debrief
        Put(Mk(24, _ => J(100)));
        var low = Mk(1, _ => 60)[0];
        low.Start = new DateTime(2026, 6, 1);
        low.Stutters = 400;
        low.MaxGpuTemp = 75;
        var why = Learner.Compare(low);
        Is(why.Any(x => x.text.Contains("unusually low") && x.level == 2) && why.Any(x => x.text.Contains("More stutters")) && why.Any(x => x.text.Contains("9° hotter")), "report explains: " + string.Join(" / ", why.Select(x => x.text)));
        low.Seconds = 200;
        Is(Learner.Compare(low)[0].text.Contains("too short"), "short session not judged");
        Is(Learner.Compare(History.All()[0]).Count == 0, "first session has nothing to compare with");
        var early = Learner.Compare(History.All()[5]);
        Is(early.Count > 0, "older report uses what came before it");
        // preflight
        Put(Mk(30, _ => J(100), (k, r) =>
        {
            if (k >= 24)
                r.MaxGpuTemp = 80;
            r.MaxGpuTemp += k % 3;
        }));
        var pf = Learner.Preflight("g", "G");
        Is(pf.Any(c => !c.Ok && c.Text.Contains("GPU's peak")), "pre-flight warns of a hotter card");
        Put(Mk(45, _ => J(100), (k, r) =>
        {
            if (k >= 24)
                r.MaxGpuTemp = 80;
            r.MaxGpuTemp += k % 3;
        }));
        Is(Learner.Preflight("g", "G").Count == 0, "but not for ever");
        Put(Mk(30, _ => 100, (k, r) =>
        {
            if (k % 3 == 0)
            {
                r.Avg = 70 + k % 5;
                r.Low1 = 40;
                r.Busy = new()
                {
                    ["explorer"] = 900
                };
            }
            else
                r.Avg = J(100);
        }));
        Is(Learner.Preflight("g", "G").Any(c => c.Text.StartsWith("explorer is running")), "names a costly program that is running");
        // driver change named
        Put(Mk(24, k => k < 12 ? J(100) : J(70), (k, r) => r.Driver = k < 12 ? "1.0" : "2.0"));
        Is(Learner.Lessons(History.Snapshot()).Any(l => l.Kind == "shift" && l.Level == 1 && l.Text.Contains("graphics driver 1.0 → 2.0")), "driver named");
        // two rounds at once: an old one that takes long may not overwrite the new one
        {
            var many = Enumerable.Range(0, 60).SelectMany(k => Mk(12, _ => J(100), (_, r) => { r.Exe = "g" + k; r.ThrottleSeconds = 60; r.ThrottleWhat = "GPU power limit"; })).ToList();
            var few = Mk(12, _ => J(100), (_, r) => { r.ThrottleSeconds = 60; r.ThrottleWhat = "GPU heat"; });
            int wrong = 0;
            for (int i = 0; i < 20; i++)
            {
                using var began = new ManualResetEventSlim();
                var slow = Task.Run(() => { began.Set(); Learner.StudyNow(many); });
                began.Wait();
                Thread.Sleep(2);
                Learner.StudyNow(few);
                slow.Wait();
                if (Learner.PowerLimitIsNormal) wrong++;
            }
            Is(wrong == 0, $"the newer round counts, {wrong} of 20 times it did not");
        }
        // lows that only NotchHUD measures better are no lasting change of the game
        {
            List<SessionRecord> Lows(string later) => Mk(24, _ => J(100), (k, r) => { r.App = k < 12 ? "3.4.2" : later; r.Low1 = J(k < 12 ? 40 : 62); });
            bool Told(string later) => Learner.Lessons(Lows(later)).Any(l => l.Kind == "shift" && l.Text.StartsWith("The 1% low"));
            Is(Told("3.4.3"), "better lows are told");
            Is(!Told("3.4.4"), "but not when they are only measured better");
        }
        // power
        Put(Mk(12, _ => J(100), (k, r) =>
        {
            r.ThrottleSeconds = 60;
            r.ThrottleWhat = "GPU power limit";
        }));
        Is(Learner.PowerLimitIsNormal, "power limit normal");
        Put(Mk(12, _ => J(100), (k, r) =>
        {
            r.ThrottleSeconds = 60;
            r.ThrottleWhat = "GPU heat";
        }));
        Is(!Learner.PowerLimitIsNormal, "heat is never normal");
        // threads: a study while sessions are added and removed
        Exception? ex = null;
        var th = new Thread(() =>
        {
            try
            {
                for (int i = 0; i < 60; i++)
                    Learner.StudyNow(History.Snapshot());
            }
            catch (Exception e)
            {
                ex = e;
            }
        });
        th.Start();
        for (int i = 0; i < 300; i++)
        {
            var r = Mk(1, _ => 100)[0];
            r.Start = r.Start.AddDays(500 + i);
            History.Add(r);
            if (i % 3 == 0)
                History.Remove(new[] { r });
        }

        th.Join();
        Is(ex == null, "threads: " + ex?.Message);
        var big = Mk(1000, _ => J(100), (k, r) =>
        {
            r.Exe = "g" + k % 12;
            r.Game = r.Exe;
            r.Busy = new()
            {
                ["a" + k % 4] = 600
            };
        });
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Learner.Lessons(big);
        Console.WriteLine($"1000 sessions: {sw.ElapsedMilliseconds} ms");
        Is(sw.ElapsedMilliseconds < 4000, "fast enough");
        Put(big);
        sw.Restart();
        Learner.For("g1", "g1");
        Console.WriteLine($"at game start: {sw.Elapsed.TotalMilliseconds:0.0} ms");
        Is(Hardware.WindowsBuild.Contains('.'), "build " + Hardware.WindowsBuild);
        Console.WriteLine($"driver of RX 570: '{Hardware.DriverOf("Radeon RX 570 Series")}', build {Hardware.WindowsBuild}");
        NotchWindow.EndToEnd(Is);
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}

sealed partial class NotchWindow
{
    public static void EndToEnd(Action<bool, string> Is)
    {
        Config.ReadOnly = false;
        History.Remove(History.All().ToList());
        (History.CpuNow, History.GpuNow) = ("", "");
        var win = new NotchWindow(preview: true);
        _ = win.Handle;
        win._config.Summary = false;
        win._config.CheckUpdates = false;
        Learner.Enabled = true;
        for (int k = 0; k < 7; k++)
        {
            var s = new GameSession
            {
                Pid = 999999,
                Name = "Demo",
                Exe = "demo",
                Key = "demo",
                Version = "1." + k,
                Start = DateTime.Now.AddDays(k - 10),
                StartTick = Environment.TickCount64
            };
            var h = new Hist();
            for (int i = 0; i < 60000; i++)
                h.Add(10 + (i % 7) * .2f, i % 3000 == 0 ? 1 : 0);
            s.LastHist = h;
            s.BucketSec = 10;
            for (int i = 0; i < 130; i++)
                s.Timeline.Add(95);
            win._advisor.Reset();
            s.Forecasts = win._advisor.Forecasts;
            s.Forecasts["vramsoon"] = new[]
            {
                2,
                0
            };
            s.Forecasts["heatsoon"] = new[]
            {
                0,
                0
            };
            s.Acc.Busy["updater"] = 70;
            s.Acc.LowMemorySeconds = 5;
            win._session = s;
            win.EndSession();
        }

        var all = History.All();
        Is(all.Count == 7, "seven sessions stored");
        var r = all[^1];
        Is(r.Curve!.Count == 44 && r.CurveSec == 30 && r.Curve[0] == 95, "curve stored " + r.Curve.Count + "x" + r.CurveSec);
        Is(r.Forecasts!["vramsoon"][0] == 2 && !r.Forecasts.ContainsKey("heatsoon"), "score sheet stored");
        Is(r.Busy!["updater"] == 70 && r.LowMemorySeconds == 5 && r.GameVersion == "1.6" && r.Windows.Length > 4 && r.App.Length > 4, "context stored");
        for (int i = 0; i < 100 && History.All().Count > 0; i++)
            Thread.Sleep(10);
        var disk = System.Text.Json.JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(Path.Combine(Log.Folder, "history.json")))!;
        Is(disk.Count == 7 && disk[6].Forecasts!["vramsoon"][0] == 2 && disk[6].Curve!.Count == 44, "and on disk");
        var know = Learner.For("demo", "Demo");
        Is(know.Forecasts["vramsoon"].Muted() && know.Base is { Sessions: 7 }, "the next session starts wiser");
        Is(File.ReadAllText(Path.Combine(Log.Folder, "log.txt")).Contains("learned "), "studied after each session");
        Is(r.Note.Length > 0 && SessionReport.Explain(r).Any(x => x.text.Contains("normal range")), "report uses it");
        var f = new LearnedForm(true)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ShowInTaskbar = false
        };
        f.Show();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000 && !f.Controls.OfType<Label>().Any(l => l.Text.Contains("things learned")))
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }

        Is(f.Controls.OfType<Label>().Any(l => l.Text.Contains("things learned from 7")), "window fills");
        f.Close();
        win.Dispose();
    }
}
