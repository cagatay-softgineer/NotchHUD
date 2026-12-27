using System.Text.Json;

namespace NotchHUD;
static class NewTestsMain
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

    static SessionRecord S(int day, float fps, Action<SessionRecord>? more = null, string g = "G")
    {
        var r = new SessionRecord
        {
            Game = g,
            Exe = g.ToLower(),
            Start = new DateTime(2026, 1, 1, 20, 0, 0).AddDays(day),
            Seconds = 2400,
            Avg = fps,
            Low1 = fps * .6f,
            MaxGpuTemp = 66,
            MaxCpuTemp = 75,
            Stutters = 30,
            Limit = "GPU",
            AvgGpuLoad = 97,
            Busy = new(),
            Forecasts = new()
        };
        more?.Invoke(r);
        return r;
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        Learner.Hz = 144;
        History.All();
        var rnd = new Random(5);
        float J(float f, float n = .08f) => f * (1 + (float)(rnd.NextDouble() - .5) * 2 * n);
        // ---- histogram: 90% of the TIME at 100 FPS, 10% at 50
        var h = new Hist();
        for (int i = 0; i < 9000; i++)
            h.Add(10, 0);
        for (int i = 0; i < 500; i++)
            h.Add(20, 0);
        Is(Math.Abs(h.FpsHeld(.95) - 50) < 1 && Math.Abs(h.FpsHeld(.85) - 100) < 1, "held by time " + h.FpsHeld(.95) + " " + h.FpsHeld(.85));
        Is(new Hist().FpsHeld(.95) == 0, "empty");
        h = new Hist();
        for (int i = 0; i < 5; i++)
            h.Add(5000, 1);
        Is(h.FpsHeld(.95)is> 0 and < 6, "only freezes " + h.FpsHeld(.95));
        // long stutters of different length: the lows come from each of them, not from the longest
        {
            var times = Enumerable.Repeat(16.7f, 20000).Concat(Enumerable.Range(0, 35).Select(i => 110f + i * 5)).Append(900f).ToList();
            h = new Hist();
            foreach (float t in times) h.Add(t, 0);
            foreach (double part in new[] { .01, .001 })
            {
                int k = (int)Math.Ceiling(times.Count * part);
                double want = 1000 / times.OrderDescending().Take(k).Average(t => (double)t);
                Is(Math.Abs(h.LowFps(part) - want) < want * .005, $"the lowest {part:0.0%} are {h.LowFps(part):0.00}, should be {want:0.00}");
            }
            Is(Math.Abs(h.Clone().LowFps(.001) - h.LowFps(.001)) < .0001, "a copy says the same");
        }
        // stutters on a timer, and random ones that only look like it now and then
        {
            var r = new Random(3);
            int random = 0, timer = 0, rounds = 20000;
            for (int k = 0; k < rounds; k++)
            {
                int many = 6 + r.Next(10);
                double atX = 0, atY = 0;
                var x = new double[many]; var y = new double[many];
                for (int i = 0; i < many; i++) { x[i] = atX += 4000 + r.Next(9000); y[i] = atY += 5000 + r.Next(-60, 61); }
                if (FrameTracker.Period(x) > 0) random++;
                if (FrameTracker.Period(y) is > 4800 and < 5200) timer++;
            }
            Is(random < rounds * .001, $"random stutters taken for a timer {random} of {rounds} times");
            Is(timer == rounds, $"a timer found {timer} of {rounds} times");
        }
        // pings that nobody answers
        Is(NetProbe.IsBlocked(0, false) && NetProbe.IsBlocked(1, true) && !NetProbe.IsBlocked(2, false) && !NetProbe.IsBlocked(0, true), "blocked pings are not lost ones");
        {
            var acc = new Acc();
            for (int i = 0; i < 100; i++) acc.AddPing(float.NaN);
            Is(acc.AvgPing == 0 && acc.PingLoss == 100, "no answer at all");
        }
        // ---- detective through the advisor, as in a game
        using var m = new Sensors();
        m.CpuTemp = 60;
        m.GpuTemp = 60;
        m.GpuLoad = 97;
        m.CpuLoad = 30;
        m.CpuMaxThread = 50;
        m.VramTotalMB = 4096;
        m.VramUsedMB = 4080;
        m.RamTotalGB = 32;
        m.RamUsedGB = 12;
        m.Cpu = Hardware.Cpu("AMD Ryzen 7 9800X3D", float.NaN);
        (Advisor, Clue) Play(int secs, Func<int, bool> disk, Func<int, bool> spike, Func<int, string?>? phase = null, Action<int>? each = null, float period = 0)
        {
            var ad = new Advisor();
            ad.Reset();
            var hh = new Hist();
            int spikes = 0;
            for (int i = 0; i < secs; i++)
            {
                m.DiskReadMBs = disk(i) ? 60 : 0;
                each?.Invoke(i);
                hh.Add(1000, spike(i) ? 1 : 0);
                spikes += spike(i) ? 1 : 0;
                ad.Update(new FrameStats { Current = 100, Average = 100, Low1 = 60, Low01 = 40, FramesLastSec = 100, Samples = 9000, MedianMs = 10, Phase = phase?.Invoke(i) ?? "", SpikePeriodMs = period, SpikeSeq = spikes }, m, i * 1000L + 60000, hh);
            }

            return (ad, ad.Clue(true));
        }

        bool D(int i) => (i * 7919 % 997) < 120;
        var(ad1, c1) = Play(3000, D, i => D(i) ? i % 2 == 0 : i % 90 == 0);
        Is(c1.Cause == Detective.Disk && c1.Lift > 3 && c1.Share > 40, "disk named, not the video memory that is always full: " + c1);
        Is(c1.Unsure == Detective.Vram, "full memory left open");
        Is(ad1.Insights.Any(x => x.Contains("times as often while the game reads from the disk")), "live insight: " + string.Join("|", ad1.Insights));
        var(ad2, c2) = Play(3000, _ => false, i => i % 37 == 0);
        Is(c2.Cause == "" && c2.Unsure == Detective.Vram, "nothing to compare: no cause, but memory not ruled out");
        Is(ad2.Insights.Any(x => x.Contains("may come from full video memory")), "says so live");
        m.VramUsedMB = 2000;
        var(_, c3) = Play(3000, D, i => i % 37 == 0);
        Is(c3.Cause == "" && c3.Unsure == "", "unrelated disk reads are not blamed " + c3);
        var(_, c4) = Play(3000, _ => false, i => i < 120 && i % 4 == 0 || i % 200 == 0, i => "");
        Is(c4.Cause == Detective.Loading, "first minutes: " + c4);
        var(_, c5) = Play(3000, _ => false, i => (i is> 1010 and < 1110) && i % 4 == 0 || (i is> 1710 and < 1810) && i % 4 == 0 || i % 250 == 0, i => i is >= 1000 and < 1010 || i is >= 1700 and < 1710 ? "loading" : "");
        Is(c5.Cause == Detective.Loading, "after each loading screen: " + c5);
        var(_, c6) = Play(3000, _ => false, i => i / 300 % 3 == 1 && i % 5 == 0 || i % 200 == 0, null, i =>
        {
            bool on = i / 300 % 3 == 1;
            m.HogPct = on ? 20 : 0;
            m.HogName = on ? "updater" : "";
        });
        Is(c6.Cause == "updater being busy" && Detective.When(c6.Cause) == "while updater is busy" && Detective.Advice(c6.Cause).Length > 0, "names the program: " + c6);
        m.HogPct = 0;
        m.HogName = "";
        var(_, c7) = Play(600, _ => false, i => i % 2 == 0, null, null, 2000);
        Is(c7.Cause == Detective.Timer && c7.Lift == 0, "timer: " + c7);
        Is(Play(100, D, D).Item2 == Clue.None, "too short to say");
        Is(new Detective().Find(true) == Clue.None, "nothing at all");
        // report and debrief wording
        var rec = S(0, 100, r =>
        {
            r.StutterCause = Detective.Disk;
            r.StutterLift = 4.2f;
            r.StutterShare = 45;
        });
        Is(SessionReport.Explain(rec).Any(x => x.text.Contains("4.2 times as often while the game reads from the disk, which accounts for about 45%")), "report");
        Is(Advisor.Debrief(rec, null).Contains("(4.2 times as often while the game reads from the disk)"), "debrief " + Advisor.Debrief(rec, null));
        rec = S(0, 100, r => r.StutterCause = "full video memory");
        Is(SessionReport.Explain(rec).Any(x => x.text.Contains("mostly during full video memory")), "old records read as before");
        rec = S(0, 100, r => r.StutterUnsure = Detective.Vram);
        Is(SessionReport.Explain(rec).Any(x => x.text.Contains("They may come from full video memory")), "unsure in report");
        // ---- learner
        List<Lesson> L(IEnumerable<SessionRecord> l)
        {
            Learner.VramNow = 0;
            return Learner.Lessons(l.ToList());
        }

        var six = L(Enumerable.Range(0, 6).Select(k => S(k, J(100), r =>
        {
            r.Held95 = 62;
            if (k != 2)
                (r.StutterCause, r.StutterLift, r.StutterShare) = (Detective.Disk, 3 + k * .1f, 40);
        })));
        Is(six.Any(l => l.Kind == "cause" && l.Text.Contains("while the game reads from the disk") && l.Basis.StartsWith("5 of 6")), "cause learned");
        Is(six.Any(l => l.Kind == "cap" && l.Text.Contains("60 FPS")), "cap learned");
        Is(!L(Enumerable.Range(0, 6).Select(k => S(k, J(100), r =>
        {
            r.Held95 = 95;
            if (k < 2)
                (r.StutterCause, r.StutterLift) = (Detective.Disk, 3);
        }))).Any(l => l.Kind is "cause" or "cap"), "twice in six is no pattern, even pacing needs no cap");
        Is(L(Enumerable.Range(0, 4).Select(k => S(k, J(400), r => r.Held95 = 250))).Any(l => l.Kind == "cap" && l.Text.Contains("141")), "cap under the refresh rate");
        Is(!L(Enumerable.Range(0, 4).Select(k => S(k, J(100), r =>
        {
            r.Held95 = 62;
            r.Limit = "Cap";
        }))).Any(l => l.Kind == "cap"), "already capped");
        var lim = L(Enumerable.Range(0, 20).Select(k => S(k, J(100), r =>
        {
            r.VramTotalMB = 4096;
            r.PeakVramMB = k % 2 == 0 ? 4050 : 3000;
            if (k % 5 == 0)
                r.Limit = "CPU";
        })));
        Is(lim.Any(l => l.Kind == "limit" && l.Text.Contains("graphics card sets the frame rate 80%")), "limit: " + lim.FirstOrDefault(l => l.Kind == "limit")?.Text);
        Is(lim.Any(l => l.Kind == "vram" && l.Text.Contains("10 of 20")), "video memory");
        Is(!L(Enumerable.Range(0, 5).Select(k => S(k, 100))).Any(l => l.Kind == "limit"), "too little for a limit");
        Is(L(Enumerable.Range(0, 6).Select(k => S(k, J(100), r =>
        {
            r.Limit = "CPU";
            r.AvgGpuLoad = 55;
        }))).Any(l => l.Kind == "room"), "room to spare");
        Is(L(Enumerable.Range(0, 3).Select(k => S(k, 100, r => r.Limit = null != null ? "" : ""))).All(l => l.Kind != "limit"), "old records without a limit");
        // ---- changes
        Change C(int day, string g = "G", string t = "x") => new()
        {
            Text = t,
            Exe = g.ToLower(),
            Game = g,
            At = new DateTime(2026, 1, 1, 12, 0, 0).AddDays(day)
        };
        Verdict V(Change c, List<SessionRecord> l, params Change[] o) => Changes.Judge(c, l, o.Append(c).ToList());
        var up = Enumerable.Range(0, 16).Select(k => S(k, J(k < 8 ? 100 : 150))).ToList();
        var v = V(C(8), up);
        Is(v.State == 2 && v.Text.StartsWith("It helped: average FPS +") && v.Basis.StartsWith("8 sessions before, 8 after"), "helped: " + v);
        Is(V(C(8), Enumerable.Range(0, 16).Select(k => S(k, J(k < 8 ? 150 : 100))).ToList()).State == 3, "worse");
        // the lows of 3.4.4 are measured better: that must not look like the change's doing
        {
            Is(!new SessionRecord { App = "3.4.3" }.TrueLows && !new SessionRecord().TrueLows && new SessionRecord { App = "3.4.4" }.TrueLows && new SessionRecord { App = "3.10.0" }.TrueLows, "which lows are true");
            var own = new Random(8); // the checks below keep their numbers
            float N(float f) => f * (1 + (float)(own.NextDouble() - .5) * .04f);
            List<SessionRecord> Lows(Func<int, string> app, Func<int, float> low) => Enumerable.Range(0, 16).Select(k => { var r = S(k, N(100)); r.App = app(k); r.Low1 = N(low(k)); return r; }).ToList();
            var same = V(C(8), Lows(_ => "3.4.4", k => k < 8 ? 40 : 65));
            Is(same.State == 2 && same.Text.Contains("1% low"), "same version, better lows: " + same);
            var update = V(C(8), Lows(k => k < 8 ? "3.4.2" : "3.4.4", k => k < 8 ? 40 : 65));
            Is(update.State == 1 && !update.Text.Contains("1% low"), "only NotchHUD changed: " + update);
            var later = V(C(8), Lows(k => k < 13 ? "3.4.2" : "3.4.4", k => k < 8 ? 40 : k < 13 ? 55 : 90));
            SessionRecord One(string app, float low, int stutters) => new() { Game = "G", Exe = "g", Seconds = 600, Avg = 100, Low1 = low, Low01 = low / 2, Smoothness = (int)low, Stutters = stutters, App = app };
            string Row(SessionRecord a, SessionRecord b, string name) { var x = CompareForm.Rows(a, b).Single(r => r.name == name); return x.change + x.better; }
            Is(Row(One("3.4.2", 40, 9), One("3.4.4", 60, 9), "1% low") == "measured differently0" && Row(One("3.4.4", 60, 9), One("3.4.2", 40, 9), "Smoothness") == "measured differently0", "two sessions of different kinds");
            Is(Row(One("3.4.2", 40, 0), One("3.4.4", 60, 9), "1% low") == "+50%1" && Row(One("3.4.4", 40, 9), One("3.4.4", 60, 9), "0.1% low") == "+50%1", "and of the same");
            Is(later.State == 2 && later.Text.Contains("(40 → 55)"), "the update came later: " + later);
        }
        v = V(C(8), Enumerable.Range(0, 16).Select(k => S(k, J(100))).ToList());
        Is(v.State == 1 && v.Basis.Contains("would not stand out"), "no difference: " + v);
        Is(V(C(8), up.Take(9).ToList())is { State: 0 } w0 && w0.Text.StartsWith("Waiting"), "waits");
        Is(V(C(0), up).Text.StartsWith("Not enough sessions from before"), "nothing before");
        Is(V(C(8), new()).State == 0, "no history");
        v = V(C(5), Enumerable.Range(0, 20).Select(k => S(k, J(k < 8 ? 100 : 170))).ToList());
        Is(v.State == 1 && v.Text.Contains("not with this") && v.Text.Contains("9 Jan"), "jump on another day: " + v);
        Is(V(C(8), up, C(9)).State == 0, "the next change ends its evidence");
        Is(V(C(8), up, C(9, "Other")).State == 2, "changes in other games do not");
        var near = C(8);
        near.At = near.At.AddMinutes(20);
        Is(V(C(8), up, near).Basis.Contains("at the same time"), "two at once: said");
        var pc = new Change
        {
            Text = "driver",
            At = new DateTime(2026, 1, 9)
        };
        var two = up.Concat(Enumerable.Range(0, 16).Select(k => S(k, J(k < 8 ? 200 : 300), null, "H"))).ToList();
        v = V(pc, two);
        Is(v.State == 2 && v.Basis.Contains("in 2 games") && v.Text.Contains("+5"), "whole PC pools games: " + v);
        var bench = Enumerable.Range(0, 4).Select(k => S(k, J(k < 2 ? 100 : 120, .01f), r =>
        {
            r.Kind = "benchmark";
            r.Seconds = 60;
        })).ToList();
        v = V(C(2), bench);
        Is(v.State == 2 && v.Basis.Contains("benchmark runs"), "benchmarks answer with two each: " + v);
        v = V(C(8), Enumerable.Range(0, 16).Select(k => S(k, J(100), r => r.MaxGpuTemp = k < 8 ? 80 + k % 2 : 68 + k % 2)).ToList());
        Is(v.State == 2 && v.Text.Contains("GPU peak −12°") && v.Basis.Contains("room"), "cleaned cooler: " + v);
        Is(V(C(8), Enumerable.Range(0, 16).Select(k => S(k, J(k < 8 ? 100 : 150), r => r.Gpu = k < 8 ? "Old" : "New")).ToList()).Basis.Contains("graphics card changed too"), "new card named");
        foreach (var(df, t)in new[]
        {
            (4.0, 4.31),
            (6, 3.52),
            (10, 3.04),
            (20, 2.74),
            (60, 2.57)
        }

        )
            Is(Math.Abs(Changes.Critical(df) / Crit(df) - 1) < .03, $"t at {df}: {Changes.Critical(df):0.00} against {Crit(df):0.00}");
        var drv = Enumerable.Range(0, 8).Select(k => S(k, 100, r =>
        {
            r.Gpu = "Card";
            r.Driver = k < 4 ? "1" : "2";
        })).ToList();
        Is(Changes.FoundIn(drv)is { Count: 1 } fd && fd[0].Found && fd[0].Text.Contains("1 → 2"), "driver found");
        Is(V(C(8), up.Select((r, i) =>
        {
            r.Driver = i < 11 ? "1" : "2";
            return r;
        }).ToList(), new Change { Text = "d", At = new DateTime(2026, 1, 12), Found = true })is { State: 2 } vf && vf.Basis.StartsWith("8 sessions before, 8 after") && vf.Basis.Contains("driver changed too"), "a found driver does not cut it short");
        foreach (var r in up)
            r.Driver = "";
        // ---- store, lessons, news, window
        Config.ReadOnly = false;
        foreach (var c in Changes.All())
            Changes.Remove(c);
        History.Remove(History.All().ToList());
        foreach (var r in up)
            History.All().Add(r);
        Learner.TakeNews();
        var mine = C(8, "G", "Shadows to low");
        Changes.Add(mine);
        Learner.StudyNow(History.Snapshot());
        var n = Learner.TakeNews();
        Is(n is { good: true } nn && nn.title == "It helped: Shadows to low" && nn.text.StartsWith("average FPS"), "news " + n);
        Learner.StudyNow(History.Snapshot());
        Is(Learner.TakeNews() == null, "told once");
        Is(JsonSerializer.Deserialize<List<Change>>(File.ReadAllText(Path.Combine(Log.Folder, "changes.json")))is { Count: 1 } disk && disk[0].Told && disk[0].Text == "Shadows to low", "saved");
        Is(Learner.Lessons(History.Snapshot()).Any(l => l.Kind == "change" && l.Text.StartsWith("Shadows to low, 9 Jan. It helped")), "listed with what it learned");
        var f = new ChangesForm("g", "G")
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ShowInTaskbar = false
        };
        f.Show();
        Application.DoEvents();
        var list = f.Controls.OfType<ListView>().Single();
        Is(list.Items.Count == 1 && list.Items[0].SubItems[3].Text.StartsWith("It helped"), "window lists it");
        f.Type("  ");
        f.AddChange();
        Is(Changes.All().Count == 1, "empty text not added");
        f.Type("Fog off");
        f.AddChange();
        Is(Changes.All()is { Count: 2 } l2 && l2[1].Text == "Fog off" && l2[1].Exe == "g" && Math.Abs((l2[1].At - DateTime.Now).TotalSeconds) < 5 && list.Items.Count == 2, "added from the window");
        list.Items[0].Selected = true;
        Application.DoEvents();
        f.Controls.OfType<Panel>().Single().Controls.OfType<Button>().Single(b => b.Text == "Remove").PerformClick();
        Is(Changes.All()is { Count: 1 } l3 && l3[0].Text == "Shadows to low", "removed again");
        f.Close();
        // disk reading, live, on this very process
        using var s = new Sensors();
        typeof(Sensors).GetField("GamePid")!.SetValue(s, Environment.ProcessId);
        var sd = typeof(Sensors).GetMethod("SampleDisk", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        string tmp = Path.Combine(Log.Folder, "big.bin");
        File.WriteAllBytes(tmp, new byte[64 << 20]);
        sd.Invoke(s, null);
        Is(s.DiskReadMBs == 0, "first reading counts nothing");
        Thread.Sleep(400);
        File.ReadAllBytes(tmp);
        Thread.Sleep(200);
        sd.Invoke(s, null);
        Is(s.DiskReadMBs is> 60 and < 400, "64 MB read shows up: " + s.DiskReadMBs);
        Thread.Sleep(500);
        sd.Invoke(s, null);
        Is(s.DiskReadMBs < 40, "quiet again " + s.DiskReadMBs);
        File.Delete(tmp);
        var tw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 200; i++)
            sd.Invoke(s, null);
        Console.WriteLine($"disk sample {tw.Elapsed.TotalMilliseconds / 200:0.000} ms");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    // exact quantile for 1.25% two-sided, by integrating the density
    static double Crit(double v)
    {
        double F(double t)
        {
            int N = 20000;
            double s = 0, st = t / N;
            double f(double x) => Math.Pow(1 + x * x / v, -(v + 1) / 2);
            for (int i = 0; i < N; i++)
                s += (f(i * st) + 4 * f((i + .5) * st) + f((i + 1) * st)) * st / 6;
            double tot = 0;
            double B = 2000;
            int M = 400000;
            double q = B / M;
            for (int i = 0; i < M; i++)
                tot += f((i + .5) * q) * q;
            return s / tot;
        }

        double lo = 1, hi = 8;
        for (int i = 0; i < 25; i++)
        {
            double mid = (lo + hi) / 2;
            if (F(mid) < 1 - .0125)
                lo = mid;
            else
                hi = mid;
        }

        return (lo + hi) / 2;
    }
}
