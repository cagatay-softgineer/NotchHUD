using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NotchHUD;

/// <summary>Compiling shaders and bursts of work as causes of stutters: invented sessions, and real Direct3D 12 compiling.</summary>
static class CauseTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + what); }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Config.ReadOnly = true;
        Intervals();
        Sessions();
        foreach (int s in new[] { 330, 600, 1800 })
        {
            var (named, maybe) = Program(s, true, 400);
            var (wrong, hinted) = Program(s, false, 400);
            Console.WriteLine($"a busy program in {s} s: named {named} and hinted at {maybe} of 400 times, when innocent {wrong} and {hinted}");
            Is(s < 600 ? named + maybe >= 390 : named >= 390, "the program is found");
            Is(wrong <= 8 && hinted <= 8, "and hardly ever blamed for nothing");
        }
        Alarms();
        Records();
        Replays();
        Speed();
        OwnLoad();
        RealShaders();
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    static double Shaders(FrameTracker t, int pid) => t.TryGet(pid, new float[4096], false, out var s) ? s.ShaderMs : -1;

    /// <summary>Several threads at once count once, ends that never come are given up.</summary>
    static void Intervals()
    {
        using var t = new FrameTracker();
        const int Pid = 4242;
        void P(double ts) => t.Present(Pid, ts, Environment.TickCount64, true);
        P(0); P(10);
        Is(Shaders(t, Pid) == 0, "none");
        t.Compile(Pid, 1, true, 12); t.Compile(Pid, 1, false, 32); P(35);
        Is(Shaders(t, Pid) == 20, "one of 20 ms");
        t.Compile(Pid, 1, true, 40); t.Compile(Pid, 2, true, 45); t.Compile(Pid, 1, false, 60); t.Compile(Pid, 2, false, 70); P(71);
        Is(Shaders(t, Pid) == 50, "two threads side by side: 40 to 70");
        t.Compile(Pid, 3, true, 100); P(130);
        Is(Shaders(t, Pid) == 80, "still going on at the last frame");
        t.Compile(Pid, 3, false, 140); P(150);
        Is(Shaders(t, Pid) == 90, "and then over");
        t.Compile(Pid, 9, false, 160); P(170);
        Is(Shaders(t, Pid) == 90, "an end without a start");
        t.Compile(Pid, 5, true, 200); P(210); t.Compile(Pid, 6, true, 100_000); t.Compile(Pid, 6, false, 100_010); P(100_020);
        Is(Math.Abs(Shaders(t, Pid) - 100) < 1, "a lost end is given up: " + Shaders(t, Pid));
        t.Compile(777, 1, true, 5); t.Compile(777, 1, false, 9);
        Is(Shaders(t, 777) == -1, "a program without frames");
    }

    static Sensors Calm()
    {
        var m = new Sensors { CpuTemp = 60, GpuTemp = 60, GpuLoad = 97, CpuLoad = 20, CpuMaxThread = 50, VramTotalMB = 8192, VramUsedMB = 4000, RamTotalGB = 32, RamUsedGB = 12 };
        m.Cpu = Hardware.Cpu("AMD Ryzen 7 9800X3D", float.NaN);
        return m;
    }

    /// <summary>Plays seconds through the advisor, the way the notch does.</summary>
    static (Advisor, Clue) Play(int secs, Func<int, bool> spike, Func<int, int> shaders, Func<int, float> cpu, Func<int, float>? disk = null, Func<int, float>? others = null)
    {
        using var m = Calm();
        var ad = new Advisor();
        ad.Reset();
        var h = new Hist();
        int spikes = 0;
        double ms = 0;
        for (int i = 0; i < secs; i++)
        {
            (m.CpuLoad, m.DiskReadMBs, m.OwnCpu) = (cpu(i), disk?.Invoke(i) ?? 0, others == null ? float.NaN : cpu(i) - others(i));
            ms += shaders(i);
            if (spike(i)) spikes++;
            h.Add(1000, spike(i) ? 1 : 0);
            ad.Update(new FrameStats { Current = 100, Average = 100, Low1 = 60, Low01 = 40, FramesLastSec = 100, Samples = 9000, MedianMs = 10, Phase = "", SpikeSeq = spikes, ShaderMs = ms }, m, i * 1000L + 60000, h);
        }
        return (ad, ad.Clue(true));
    }

    static void Sessions()
    {
        var r = new Random(3);
        bool[] Some(int n, double p) => Enumerable.Range(0, n).Select(_ => r.NextDouble() < p).ToArray();
        const int N = 2400;
        var on = Some(N, .06); var noise = Some(N, .01); var hit = on.Select((x, i) => x && r.NextDouble() < .6 || noise[i]).ToArray();
        float Quiet() => 18 + r.Next(5);
        var (ad, c) = Play(N, i => hit[i], i => on[i] ? 40 + r.Next(200) : 0, _ => Quiet());
        Is(c.Cause == Detective.Shaders && c.Lift > 5, "shaders named: " + c);
        Is(ad.Insights.Any(x => x.Contains("while the game compiles shaders")), "said live: " + string.Join("|", ad.Insights));
        (_, c) = Play(N, i => hit[i], i => on[i] ? 3 : 0, _ => Quiet());
        Is(c.Cause == "", "3 ms of compiling is not a stutter: " + c);
        (_, c) = Play(N, i => hit[i], _ => 0, i => on[i] ? 45 : Quiet());
        Is(c.Cause == Detective.Burst, "burst named: " + c);
        (_, c) = Play(N, i => hit[i], _ => 0, i => on[i] ? 45 : Quiet(), null, i => on[i] ? 26 : 1);
        Is(c.Cause != Detective.Burst, "work of other programs is not the game's: " + c);
        (_, c) = Play(N, i => noise[i], _ => 200, i => 40 + i % 3);
        Is(c.Cause == "", "always compiling, always busy: not blamed " + c);
        (_, c) = Play(N, i => hit[i], _ => 0, i => i / 600 % 2 == 0 ? 20 : 26);
        Is(c.Cause == "", "a slow change of load is no burst: " + c);
        // two causes side by side
        var two = Some(N, .06); var both = on.Select((x, i) => (x || two[i]) && r.NextDouble() < .6 || noise[i]).ToArray();
        (ad, c) = Play(N, i => both[i], i => on[i] ? 60 : 0, _ => Quiet(), i => two[i] ? 4 : 0);
        Is(new[] { c.Cause, c.Also }.Order().SequenceEqual(new[] { Detective.Shaders, Detective.Disk }.Order()), "both named: " + c);
        Is(c.Share + c.AlsoShare <= 100 && c.Share >= c.AlsoShare, "shares add up: " + c);
        // the same seconds under two names are one cause
        (_, c) = Play(N, i => hit[i], i => on[i] ? 60 : 0, i => on[i] ? 45 : Quiet(), i => on[i] ? 4 : 0);
        Is(c.Cause.Length > 0 && c.Also == "", "one cause is not told twice: " + c);
    }

    /// <summary>A program that is busy in spells of 8 to 15 seconds: named when it is the reason, and how often when it is not.</summary>
    static (int named, int maybe) Program(int secs, bool guilty, int rounds)
    {
        int named = 0, maybe = 0;
        Parallel.For(0, rounds, k =>
        {
            var r = new Random(k + secs);
            using var m = Calm();
            bool[] Spells() { var x = new bool[secs]; for (int t = 5 + r.Next(30); t < secs;) { int end = t + 8 + r.Next(8); for (; t < end && t < secs; t++) x[t] = true; t += 12 + r.Next(28); } return x; }
            var busy = Spells(); var trouble = guilty ? busy : Spells();
            var d = new Detective();
            for (int i = 0; i < secs; i++)
            {
                if (i % 5 == 0) { bool b = Enumerable.Range(Math.Max(0, i - 4), 5).Count(j => j < secs && busy[j]) >= 1; (m.HogPct, m.HogName) = b ? (45, "Indexer") : (.2f, "svchost"); }
                m.CpuLoad = busy[i] ? 60 : 12 + r.Next(4);
                m.OwnCpu = 10 + r.Next(4);
                d.Add(trouble[i] && r.NextDouble() < .45 ? 1 : 0, false, m);
            }
            var c = d.Find(true);
            if (c.Cause.Length > 0) Interlocked.Increment(ref named);
            if (c.Maybe.Length > 0) Interlocked.Increment(ref maybe);
        });
        return (named, maybe);
    }

    /// <summary>Nothing has to do with the stutters: how often is something blamed?</summary>
    static void Alarms()
    {
        int wrong = 0, second = 0, first = 0;
        const int Rounds = 300;
        Parallel.For(0, Rounds, k =>
        {
            var r = new Random(k);
            using var m = Calm();
            var d = new Detective();
            int left = 0, disk = 0, shader = 0, spell = 0;
            int secs = 900 + r.Next(5000);
            for (int i = 0; i < secs; i++)
            {
                // Everything comes in spells, as it does in games.
                if (r.NextDouble() < .01) left = 2 + r.Next(15);
                if (r.NextDouble() < .01) disk = 2 + r.Next(15);
                if (r.NextDouble() < .005) shader = 2 + r.Next(20);
                if (r.NextDouble() < .012) spell = 3 + r.Next(10);
                m.CpuLoad = left-- > 0 ? 40 + r.Next(20) : 18 + r.Next(6);
                m.DiskReadMBs = disk-- > 0 ? 1 + r.Next(9) : 0;
                m.ShaderMs = shader-- > 0 ? 20 + r.Next(300) : 0;
                d.Add(r.NextDouble() < (spell-- > 0 ? .5 : .02) ? 1 : 0, false, m);
            }
            var c = d.Find(true);
            if (c.Cause.Length > 0) Interlocked.Increment(ref wrong);
            // The same with one real cause: is a second one made up?
            d = new Detective();
            left = disk = shader = spell = 0;
            for (int i = 0; i < secs; i++)
            {
                if (r.NextDouble() < .01) left = 2 + r.Next(15);
                if (r.NextDouble() < .01) disk = 2 + r.Next(15);
                if (r.NextDouble() < .005) shader = 2 + r.Next(20);
                if (r.NextDouble() < .012) spell = 3 + r.Next(10);
                bool real = shader-- > 0;
                m.CpuLoad = left-- > 0 ? 40 + r.Next(20) : 18 + r.Next(6);
                m.DiskReadMBs = disk-- > 0 ? 1 + r.Next(9) : 0;
                m.ShaderMs = real ? 20 + r.Next(300) : 0;
                d.Add(r.NextDouble() < (real ? .6 : spell-- > 0 ? .4 : .01) ? 1 : 0, false, m);
            }
            c = d.Find(true);
            if (c.Cause == Detective.Shaders) Interlocked.Increment(ref first);
            if (c.Also.Length > 0) Interlocked.Increment(ref second);
        });
        Console.WriteLine($"with one real cause: found in {first}, a second one made up in {second} of {Rounds}");
        Is(second <= Rounds * .03 && first >= Rounds * .5, "a second cause by chance");
        Console.WriteLine($"blamed by chance: {wrong} of {Rounds}");
        Is(wrong <= Rounds * .02, $"false alarms {wrong}");
    }

    static void Records()
    {
        var r = new SessionRecord { Game = "G", Seconds = 3600, Avg = 100, Low1 = 60, Stutters = 200, StutterCause = Detective.Shaders, StutterLift = 6, StutterShare = 55, StutterAlso = Detective.Burst, StutterAlsoShare = 22 };
        string why = string.Join("\n", SessionReport.Explain(r).Select(x => x.Item1));
        Is(why.Contains("6 times as often while the game compiles shaders, which accounts for about 55%") && why.Contains("Another 22% come while the game itself has a burst of work."), "report: " + why);
        foreach (string c in new[] { Detective.Shaders, Detective.Burst }) Is(Detective.When(c).StartsWith("while") && Detective.Advice(c).Length > 20 && Detective.Plain(c) == c, "words for " + c);
        foreach (string lang in new[] { "tr", "de", "es" })
        {
            L.Use(lang);
            foreach (string c in new[] { Detective.Shaders, Detective.Burst, Detective.Disk })
            {
                Is(L.T(c) != c, $"{lang}: {c}");
                Is(L.T(Detective.Advice(c)) != Detective.Advice(c), $"{lang}: advice on {c}");
                string s = $"200 stutters. They come 6 times as often {Detective.When(c)}, which accounts for about 55% of them. {Detective.Advice(c)}", t = L.T(s);
                Is(!t.Contains("They come") && !t.Contains("while the"), $"{lang}: {t}");
            }

            // The whole report on stutters, with everything that can be in it.
            foreach (var x in new[] { r, new SessionRecord { Seconds = 3600, Stutters = 90, StutterCause = Detective.Timer }, new SessionRecord { Seconds = 340, Stutters = 39, StutterMaybe = "Indexer being busy" }, new SessionRecord { Seconds = 3600, Stutters = 90, StutterUnsure = Detective.Vram } })
            {
                string en = SessionReport.Explain(x).First(y => y.text.Contains("stutters")).text, tr = L.T(en);
                Is(!System.Text.RegularExpressions.Regex.IsMatch(tr, @"\b(They|which|come|stutters|cause|the)\b"), $"{lang}: {tr}");
                Console.WriteLine($"  {lang}: {tr}");
            }
        }
        L.Use("en");
        using var m = Calm();
        m.ShaderMs = 80;
        Is(Advisor.Likely(m, 95).Short.Contains("compiling shaders"), "alert: shaders");
        m.ShaderMs = 0; m.GameBurst = true;
        Is(Advisor.Likely(m, 95).Short.Contains("burst of work"), "alert: burst");
        m.DiskReadMBs = 2;
        Is(Advisor.Likely(m, 95).Short.Contains("new part of the world"), "alert: loading an area");
        m.VramUsedMB = 8100;
        Is(Advisor.Likely(m, 95).Short.Contains("video memory"), "full memory comes first");
    }

    static void Replays()
    {
        var r = new Recording { Game = "G", App = "3.2.0" };
        var q = new Random(1);
        for (int i = 0; i < 1200; i++)
        {
            bool s = i % 60 == 30, b = i % 60 == 50;
            r.Add(new Second { At = i, Fps = 100, Worst = s || b ? 70 : 12, Stutters = s || b ? 1 : 0, Cpu = b ? 48 : 20, Own = b ? 45 : 17 + q.Next(3), Core = 60, Gpu = 95, Vram = 50, Ram = 40, CpuClock = 5000, Shaders = s ? 65 : 0 });
        }
        var m = Replay.Moments(r);
        Is(m.Count == 40 && m.Count(x => x.Findings.FirstOrDefault()?.Key == "shaders") == 20 && m.Count(x => x.Findings.FirstOrDefault()?.Key == "burst") == 20, "each stutter has its own: " + string.Join(",", m.Select(x => x.Findings.FirstOrDefault()?.Key).Distinct()));
        Is(m[0].Cause == "The game compiled shaders for 65 ms", m[0].Cause);
        var old = new Recording { Game = "G" };
        old.Add(new Second { At = 0, Cpu = 50, Programs = { new Doing("x", 12.4f, 0), new Doing("y", 5f, 0) } });
        old.Columns.Remove("own");
        Is(old.Own(0) == 33, "an older recording: the whole without the others, " + old.Own(0));
    }

    /// <summary>The recorder on this program itself: idle, then two cores busy, while another program works all the time.</summary>
    static void OwnLoad()
    {
        using var m = new Sensors();
        using var box = new BlackBox();
        box.Begin("Self", "self", DateTime.Now, Environment.ProcessId, false);
        using var other = Process.Start(new ProcessStartInfo("powershell", "-NoProfile -Command \"$t=Get-Date; while(((Get-Date)-$t).TotalSeconds -lt 9){}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        var own = new List<float>();
        bool busy = false, stop = false;
        var work = Enumerable.Range(0, 2).Select(_ => new Thread(() => { while (!stop) if (!busy) Thread.Sleep(5); }) { IsBackground = true }).ToList();
        work.ForEach(t => t.Start());
        for (int i = 0; i < 8; i++)
        {
            busy = i >= 4;
            box.Look(new Second { At = i, Fps = 60 }, m);
            Thread.Sleep(1000);
            own.Add(m.OwnCpu);
        }
        stop = true;
        try { other.Kill(); } catch (InvalidOperationException) { }
        float two = 200f / Environment.ProcessorCount;
        Console.WriteLine($"own load, idle then two cores of {Environment.ProcessorCount} ({two:0.0}%): " + string.Join(" ", own.Select(o => o.ToString("0.0"))));
        Is(float.IsNaN(own[0]), "nothing to compare with in the first second");
        Is(own[1..4].All(o => o < two * .3f) && own[6..].All(o => o > two * .6f && o < two * 1.5f), "the game's own load, without the other program");
    }

    static void Speed()
    {
        var r = new Random(2);
        using var m = Calm();
        var d = new Detective();
        var add = Stopwatch.StartNew();
        for (int i = 0; i < 43_200; i++)
        {
            bool b = r.NextDouble() < .1;
            (m.CpuLoad, m.DiskReadMBs, m.ShaderMs) = (b ? 50 : 20, r.NextDouble() < .1 ? 3 : 0, r.NextDouble() < .1 ? 60 : 0);
            d.Add(b || m.DiskReadMBs > 0 || r.NextDouble() < .02 ? 1 : 0, false, m);
        }
        double each = add.Elapsed.TotalMilliseconds / 43_200;
        var find = Stopwatch.StartNew();
        var c = d.Find(true);
        Console.WriteLine($"twelve hours: {each * 1000:0.0} µs a second, {find.Elapsed.TotalMilliseconds:0} ms to judge, {c}");
        Is(each < .05 && find.ElapsedMilliseconds < 150, "fast enough");
    }

    // ---------------------------------------------------------- Direct3D 12

    [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(IntPtr adapter, int level, in Guid riid, out IntPtr device);
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] code, nint size, string? name, IntPtr defines, IntPtr include, string entry, string target, uint flags1, uint flags2, out IntPtr blob, out IntPtr errors);

    static unsafe void* Slot(IntPtr o, int i) => (*(void***)o)[i];

    /// <summary>Makes pipelines nobody has made before, and compares what Windows reports with a stopwatch around each.</summary>
    static unsafe void RealShaders()
    {
        if (D3D12CreateDevice(IntPtr.Zero, 0xb000, new Guid("189819f1-1db6-4b57-be54-1821339b85f7"), out IntPtr device) < 0) { Console.WriteLine("no Direct3D 12 here: real compiling is not tested"); return; }
        using var t = new FrameTracker();
        t.Start();
        if (t.Error != null) { Console.WriteLine("no right to trace here: real compiling is not tested"); return; }
        Thread.Sleep(500);
        int pid = Environment.ProcessId, made = 0;
        t.Present(pid, 1, Environment.TickCount64, true);
        double took = 0;
        var salt = new Random();
        for (int i = 0; i < 12; i++)
        {
            var body = new StringBuilder("RWStructuredBuffer<float> o : register(u0); [RootSignature(\"UAV(u0)\")] [numthreads(8,8,1)] void m(uint3 i : SV_DispatchThreadID) { float x = i.x, y = i.y;");
            for (int k = 0; k < 150; k++) body.Append($"[branch] if (x > {salt.NextDouble():0.0000}) x = sin(x * {salt.NextDouble():0.0000}) + cos(y + {salt.NextDouble():0.0000}); y = sqrt(abs(x * y)) + {salt.NextDouble():0.0000};");
            byte[] code = Encoding.ASCII.GetBytes(body.Append("o[i.x] = x + y; }").ToString());
            if (D3DCompile(code, code.Length, null, IntPtr.Zero, IntPtr.Zero, "m", "cs_5_1", 0, 0, out IntPtr blob, out _) < 0) { Is(false, "test shader"); break; }
            nint* desc = stackalloc nint[7];
            new Span<nint>(desc, 7).Clear();
            desc[1] = (nint)((delegate* unmanaged<IntPtr, void*>)Slot(blob, 3))(blob);
            desc[2] = ((delegate* unmanaged<IntPtr, nint>)Slot(blob, 4))(blob);
            IntPtr pipeline;
            Guid iid = new("765a30f3-f624-4c6f-a828-ace948622445");
            var watch = Stopwatch.StartNew();
            int r = ((delegate* unmanaged<IntPtr, void*, Guid*, IntPtr*, int>)Slot(device, 11))(device, desc, &iid, &pipeline);
            took += watch.Elapsed.TotalMilliseconds;
            if (r >= 0) { made++; Marshal.Release(pipeline); }
            Marshal.Release(blob);
        }
        // Windows hands the events over about once a second, now and then later.
        var late = Stopwatch.StartNew();
        double seen;
        do Thread.Sleep(100); while (Math.Abs((seen = Shaders(t, pid)) - took) > Math.Max(2, took * .1) && late.ElapsedMilliseconds < 8000);
        Console.WriteLine($"Direct3D 12: {made} pipelines, {took:0.0} ms by the stopwatch, {seen:0.0} ms reported by Windows, complete after {late.ElapsedMilliseconds} ms");
        Is(made == 12, "pipelines made: " + made);
        Is(Math.Abs(seen - took) <= Math.Max(2, took * .1), "reported time agrees");
        Marshal.Release(device);
    }
}
