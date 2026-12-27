using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;
/// Java pauses: against what Java itself logs, on every version given; old recordings; false alarms.
static class JavaTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAILED " + what);
        }
    }

    /// <summary>Java 8 has other switches for its log.</summary>
    static bool Old(string java)
    {
        using var p = Process.Start(new ProcessStartInfo(java, "-version") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true })!;
        return p.StandardError.ReadToEnd().Contains("\"1.8");
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Config.ReadOnly = true;
        string classes = a[0], tape = a[1];
        var javas = a[2..];
        // units
        Is(JavaPauses.PerSecond(8, 10_000_000, 50_000_000, 6) == 10_000_000, "Java 8 counts ticks");
        Is(JavaPauses.PerSecond(17, 10_000_000, 1, 6) == 1_000_000_000 && JavaPauses.PerSecond(25, 10_000_000, 1, 0) == 1_000_000_000, "17 and 25 count nanoseconds");
        Is(JavaPauses.PerSecond(0, 10_000_000, 6_000_000_000, 6) == 1_000_000_000, "unknown version, impossible as ticks");
        Is(JavaPauses.PerSecond(0, 10_000_000, 60_000_000, 6) == 10_000_000, "unknown version, possible as ticks");
        Is(JavaPauses.PerSecond(11, 10_000_000, 6_000_000_000, 0) == 10_000_000, "age unknown: no guess");
        // against Java's own log
        var runs = javas.SelectMany(j => new[] { "-XX:+UseG1GC", "-XX:+UseSerialGC", "-XX:+UseZGC" }.Select(gc => (j, gc))).Where(x => !(x.gc.Contains("ZGC") && Old(x.j))).ToList();
        var gate = new object ();
        Parallel.ForEach(runs, new ParallelOptions { MaxDegreeOfParallelism = 3 }, x =>
        {
            string log = Path.GetTempFileName();
            bool old = Old(x.j);
            var psi = new ProcessStartInfo(x.j)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                WorkingDirectory = Path.GetTempPath()
            };
            foreach (string s in new[]
            {
                "-Xmx1500m",
                x.gc
            }.Concat(old ? new[] { "-XX:+PrintGCApplicationStoppedTime", "-Xloggc:" + log } : new[] { $"-Xlog:safepoint=info:file=\"{log}\"" }).Concat(new[] { "-cp", classes, "Alloc", "6" }))
                psi.ArgumentList.Add(s);
            using var p = Process.Start(psi)!;
            // Until Java has its file of counters: on a slow PC that takes longer than on others.
            for (int i = 0; i < 100 && !Directory.GetDirectories(Path.GetTempPath(), "hsperfdata_*").Any(d => File.Exists(Path.Combine(d, p.Id.ToString()))); i++)
                Thread.Sleep(100);
            Thread.Sleep(500);
            using var j = new JavaPauses(p.Id);
            int sum = 0, most = 0;
            string text()
            {
                try
                {
                    using var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    return new StreamReader(f).ReadToEnd();
                }
                catch
                {
                    return "";
                }
            }

            double Truth(string t) => old ? Regex.Matches(t, @"stopped: ([\d.,]+) seconds").Sum(m => double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture)) * 1000 : Regex.Matches(t, @"Total: +(\d+) ns").Sum(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)) / 1e6;
            j.Take();
            double from = Truth(text());
            for (int i = 0; i < 9; i++)
            {
                Thread.Sleep(500);
                int v = j.Take();
                sum += v;
                most = Math.Max(most, v);
            }

            double truth = Truth(text()) - from;
            try
            {
                p.Kill();
            }
            catch
            {
            }

            p.WaitForExit();
            try
            {
                File.Delete(log);
            }
            catch
            {
            }

            lock (gate)
            {
                string n = string.Join("/", x.j.Replace('\\', '/').Split('/').SkipLast(2).TakeLast(2));
                Console.WriteLine($"{n} {x.gc}: read {sum} ms, Java's log {truth:0} ms, most in half a second {most} ms");
                Is(Math.Abs(sum - truth) <= Math.Max(60, truth * .15) && most <= 700, $"{n} {x.gc}");
                string about = j.About, collector = x.gc.Contains("G1") ? "G1" : x.gc.Contains("ZGC") ? "ZGC" : "Serial";
                Is(System.Text.RegularExpressions.Regex.IsMatch(about, $"^(8|17|21|25) {collector} 1$"), $"{n} {x.gc} says about itself: {about}");
            }
        });
        string A(string java) => Detective.Advice(Detective.Java, java);
        Is(A("21 G1 8").Contains("-XX:+UseZGC -XX:+ZGenerational ") && A("25 G1 8").Contains("add -XX:+UseZGC to"), "Java 21 and 25 are told about ZGC");
        Is(new[] { "", "17 G1 16", "8 Parallel 4", "21 ZGC 8", "25 Shenandoah 8", "x y z", "21" }.All(v => A(v).StartsWith("Give the game a little more memory")), "others are not");
        foreach (string lang in new[] { "tr", "de", "es" })
        {
            L.Use(lang);
            Is(new[] { "21 G1 8", "25 G1 8" }.All(v => L.T(A(v)) != A(v) && L.T(A(v)).Contains("-XX:+UseZGC") && !L.T("They stop. " + A(v)).Contains("hardly ever")), "in " + lang);
        }
        L.Use("en");
        if (!File.Exists(tape))
        {
            Console.WriteLine($"{ok} passed, {bad} failed");
            return bad;
        }

        // an old recording
        Recording Load()
        {
            using var z = new GZipStream(File.OpenRead(tape), CompressionMode.Decompress);
            return JsonSerializer.Deserialize<Recording>(z)!;
        }

        var r = Load();
        int before = r.Columns["pause"].Max();
        r.Mend();
        int after = r.Columns["pause"].Max();
        Console.WriteLine($"old recording: longest {before} -> {after} ms");
        Is(before == 10_000 && after == 100, "mended");
        r.Mend();
        Is(r.Columns["pause"].Max() == 100, "mended once only");
        var n2 = Load();
        n2.App = "3.1.1";
        n2.Mend();
        Is(n2.Columns["pause"].Max() == 10_000, "new recordings are left alone");
        // the detective on it, and slid along itself: nothing may be found then
        Clue Judge(Recording t, int slide)
        {
            var d = new Detective();
            var m = new Sensors();
            int n = t.Count;
            for (int i = 0; i < n; i++)
            {
                if (t.Phases.ContainsKey(i))
                    continue;
                int k = (i + slide) % n;
                m.VramUsedMB = t.Value("vram", k);
                m.VramTotalMB = 100;
                m.DiskReadMBs = t.Value("disk", k);
                m.CpuMaxThread = t.Value("core", k);
                m.RamUsedGB = t.Value("ram", k);
                m.RamTotalGB = 100;
                m.CpuLoad = t.Value("cpu", k);
                m.OwnCpu = t.Own(k);
                m.JavaPauseMs = t.Value("pause", k);
                m.DriverPct = t.Value("driver", k);
                d.Add(t.Value("stutters", i), false, m);
            }

            m.Dispose();
            return d.Find(true);
        }

        var found = Judge(r, 0);
        Console.WriteLine("the session: " + found);
        Is(found.Cause.Length > 0 && found.Also.Length > 0 && found.Cause != found.Also, "two causes in the real session");
        int wrong = 0;
        for (int k = 1; k <= 60; k++)
            if (Judge(r, k * 250)is var x && x.Cause.Length + x.Also.Length > 0)
                wrong++;
        Console.WriteLine($"slid along: {wrong} of 60 blamed");
        Is(wrong <= 1, "false alarms");
        var sw = Stopwatch.StartNew();
        var moments = Replay.Moments(r);
        Console.WriteLine(Replay.Summary(r, moments) + $" ({sw.ElapsedMilliseconds} ms)");
        foreach (var g in moments.GroupBy(m => m.Findings.Count > 0 ? m.Findings[0].Key : "-").OrderByDescending(g => g.Count()))
            Console.WriteLine($"  {g.Key} {g.Count()}");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
