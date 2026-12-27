namespace NotchHUD;
static class ReplayTestsMain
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

    // what 2.0 did
    static float Old(float[] ring, int n, float used, float total)
    {
        if (n < 31)
            return float.NaN;
        float s = (ring[(n - 1) & 63] - ring[(n - 31) & 63]) / 30, p = used / total * 100;
        return s > 2 && p >= 80 && p < 95 ? (total * .97f - used) / s : float.NaN;
    }

    static (int oldF, int oldH, int newF, int newH, bool everFull, bool warnedInTime) Race(Func<int, float> pct, int secs, float total, Knowledge k)
    {
        var ring = new float[64];
        var f = new VramForecast();
        int of = 0, oh = 0, nf = 0, nh = 0;
        int oOpen = -1, nOpen = -1;
        long oNext = -1, nNext = -1;
        int oc = 0, nc = 0;
        bool full = false, warned = false;
        for (int t = 0; t < secs; t++)
        {
            float p = Math.Clamp(pct(t), 0, 100), used = p / 100 * total;
            ring[t & 63] = used;
            bool isFull = p >= 95;
            if (isFull && !full)
            {
                full = true;
                warned = nf > 0;
            }

            if (oOpen >= 0 && (isFull || t >= oOpen))
            {
                if (isFull)
                    oh++;
                oOpen = -1;
            }

            if (nOpen >= 0 && (isFull || t >= nOpen))
            {
                if (isFull)
                    nh++;
                else
                    f.WasWrong();
                nOpen = -1;
            }

            float eo = Old(ring, t + 1, used, total), en = f.Update(used, total, k);
            if (eo < 90 && t >= oNext)
            {
                of++;
                oOpen = t + 180;
                oNext = t + Math.Min(1800, 300 << Math.Min(oc++, 10));
            }

            if (en < 120 && t >= nNext)
            {
                nf++;
                nOpen = t + 180;
                nNext = t + Math.Min(1800, 300 << Math.Min(nc++, 10));
            }
        }

        return (of, oh, nf, nh, full, warned);
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        // ---- the forecast against its predecessor, on simulated sessions
        var rnd = new Random(4);
        float N(float s) => (float)(rnd.NextDouble() + rnd.NextDouble() - 1) * s;
        int[] sum = new int[8];
        int leaks = 0, inTime = 0;
        for (int run = 0; run < 300; run++)
        {
            float total = run % 3 == 0 ? 4096 : run % 3 == 1 ? 8192 : 12288;
            int kind = run % 5;
            float top = (kind == 4 ? 100 : 82 + rnd.Next(12)), tau = 25 + rnd.Next(160), start = 35 + rnd.Next(30);
            float drop = 0;
            int next = 400 + rnd.Next(900), since = 0;
            float speed = .05f + (float)rnd.NextDouble() * .12f;
            float noise = 0;
            var x = Race(t =>
            {
                noise = noise * .8f + N(.5f);
                if (t == next)
                {
                    drop = 8 + rnd.Next(20);
                    since = t;
                    next = t + 400 + rnd.Next(1500);
                } // a new area empties part of it

                if (kind == 4)
                    return 45 + t * speed * .25f + noise; // a leak: never levels off
                float from = since == 0 ? start : top - drop;
                return top - (top - from) * MathF.Exp(-(t - since) / tau) + noise * .6f;
            }, 5400, total, Knowledge.None);
            sum[0] += x.oldF;
            sum[1] += x.oldH;
            sum[2] += x.newF;
            sum[3] += x.newH;
            if (kind == 4)
            {
                leaks++;
                if (x.warnedInTime)
                    inTime++;
            }
        }

        Console.WriteLine($"simulated: old {sum[1]} of {sum[0]} right, new {sum[3]} of {sum[2]} right; leaks warned in time {inTime} of {leaks}");
        Is(sum[2] * 3 < sum[0], "far fewer warnings");
        Is(sum[3] >= sum[2] * .6, "most of the new ones are right");
        Is(inTime >= leaks * .9, "leaks still warned of");
        var know = new Knowledge
        {
            VramReach = 90
        };
        var quiet = Race(t => Math.Min(89.5f, 50 + t * .1f), 1200, 4096, know);
        Is(quiet.newF == 0, "stays quiet up to what it always reached");
        var over = Race(t => 50 + t * .06f, 900, 4096, know);
        Is(over.newF == 1 && over.newH == 1, "warns once it goes beyond " + over);
        var f0 = new VramForecast();
        Is(float.IsNaN(f0.Update(float.NaN, 4096, know)) && float.IsNaN(f0.Update(1, 0, know)) && float.IsNaN(f0.Update(1, float.NaN, know)), "no readings");
        // ---- recording: columns, packing
        var r = new Recording
        {
            Game = "G",
            Exe = "g",
            Start = new DateTime(2026, 1, 1)
        };
        string[] names =
        {
            "browser",
            "sync",
            "updater",
            "chat"
        };
        Recording Make(string cause, int secs, double rate, double chance, int seed)
        {
            var q = new Random(seed);
            var rec = new Recording
            {
                Game = "G",
                Exe = "g",
                Start = new DateTime(2026, 1, 1)
            };
            for (int i = 0; i < secs; i++)
            {
                bool on = q.NextDouble() < chance;
                var s = new Second
                {
                    At = i,
                    Fps = 100,
                    Worst = 14,
                    Cpu = 40 + q.Next(10),
                    Core = 70 + q.Next(15),
                    Gpu = 90 + q.Next(8),
                    Vram = 88,
                    Ram = 55,
                    Disk = q.Next(3),
                    Driver = q.Next(6),
                    Pause = q.Next(9),
                    CpuClock = 5000 + q.Next(80),
                    GpuTemp = 70
                };
                s.Programs.Add(new("browser", 1 + (float)q.NextDouble() * 2, 0));
                if (on)
                    switch (cause)
                    {
                        case "java":
                            s.Pause = 90 + q.Next(100);
                            break;
                        case "program":
                            s.Programs.Insert(0, new("updater", 14 + q.Next(20), 0));
                            break;
                        case "disk2":
                            s.Programs.Add(new("sync", 1, 80 + q.Next(90)));
                            break;
                        case "driver":
                            s.Driver = 45 + q.Next(40);
                            break;
                        case "disk":
                            s.Disk = 60 + q.Next(90);
                            break;
                        case "start":
                            s.Started.Add("updater");
                            break;
                    }

                if (on && q.NextDouble() < .8 || q.NextDouble() < rate)
                {
                    s.Stutters = 1 + q.Next(2);
                    s.Worst = 40 + q.Next(120);
                }

                rec.Add(s);
            }

            return rec;
        }

        foreach (var c in new[]
        {
            "java",
            "program",
            "disk2",
            "driver",
            "disk",
            "start"
        }

        )
        {
            var rec = Make(c, 1800, .004, .03, c.GetHashCode() & 99);
            var m = Replay.Moments(rec);
            int right = m.Count(x => x.Findings.Count > 0 && x.Findings[0].Key == c);
            string s = Replay.Summary(rec, m);
            Is(right >= m.Count * .7, $"{c}: named in {right} of {m.Count}");
            Is(s.Contains("came together with"), c + " summary: " + s);
            if (a.Length > 0)
                Console.WriteLine(s);
        }

        // nothing linked: no cause may be made up
        int made = 0;
        for (int k = 0; k < 20; k++)
        {
            var rec = Make("java", 1500, .03, 0, k);
            var rq = new Random(k + 500);
            for (int i = 0; i < rec.Count; i++)
                if (rq.NextDouble() < .05)
                    rec.Columns["pause"][i] = 100;
            if (Replay.Summary(rec, Replay.Moments(rec)).Contains("came together"))
                made++;
        }

        Is(made <= 1, $"made-up causes: {made} of 20");
        var full = Make("java", 1200, .02, 0, 3);
        for (int i = 0; i < full.Count; i++)
            full.Columns["vram"][i] = 97;
        Is(Replay.Moments(full).All(x => x.Findings.All(f => f.Key != "vram")), "always full memory is not blamed");
        Is(Replay.Moments(new Recording()).Count == 0 && Replay.Summary(new Recording(), new()).Contains("No stutters"), "empty recording");
        // scenes are left out
        var sc = Make("disk", 600, 0, 0, 1);
        sc.Phases[100] = "loading";
        sc.Columns["stutters"][100] = 5;
        Is(Replay.Moments(sc).Count == 0, "loading screens left out");
        // ---- on disk
        Config.ReadOnly = false;
        if (Directory.Exists(Path.Combine(Log.Folder, "replays")))
            Directory.Delete(Path.Combine(Log.Folder, "replays"), true);
        var big = Make("java", 28800, .02, .05, 9);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var packed = big.Pack();
        Recording.Save(packed, big.Start);
        long t1 = sw.ElapsedMilliseconds;
        var back = Recording.Load(big.Start)!;
        Is(back.Count == big.Count && back[777].Programs.Count == big[777].Programs.Count && back[777].Pause == big[777].Pause, "comes back the same");
        sw.Restart();
        var mm = Replay.Moments(back);
        string sm = Replay.Summary(back, mm);
        Console.WriteLine($"8 h: {packed.Length / 1024} KB, saved in {t1} ms, {mm.Count} moments explained in {sw.ElapsedMilliseconds} ms");
        Is(sw.ElapsedMilliseconds < 6000, "fast enough");
        for (int i = 1; i <= 25; i++)
            Recording.Save(Make("java", 70, 0, 0, 1).Pack(), big.Start.AddDays(i));
        Is(Directory.GetFiles(Path.Combine(Log.Folder, "replays")).Length == 20 && !Recording.Has(big.Start) && Recording.Has(big.Start.AddDays(25)), "keeps the newest twenty");
        File.WriteAllText(Directory.GetFiles(Path.Combine(Log.Folder, "replays"))[0], "rubbish");
        Is(Recording.Load(big.Start.AddDays(6)) == null, "a damaged file is no recording");
        // ---- live: this PC's programs, and a real Java
        using var m0 = new Sensors();
        using var box = new BlackBox();
        System.Diagnostics.Process? java = null;
        string? jp = a.FirstOrDefault(x => x.EndsWith("java.exe"));
        if (jp != null)
        {
            string dir = Path.Combine(Log.Folder, "www");
            Directory.CreateDirectory(dir);
            var psi = new System.Diagnostics.ProcessStartInfo(jp)
            {
                CreateNoWindow = true,
                UseShellExecute = false
            };
            foreach (string x in new[]
            {
                "-Xmx16m",
                "-XX:+UseSerialGC",
                "-m",
                "jdk.httpserver",
                "-b",
                "127.0.0.1",
                "-p",
                "18999",
                "-d",
                dir
            }

            )
                psi.ArgumentList.Add(x);
            java = System.Diagnostics.Process.Start(psi)!;
            // Until it answers: a slow PC needs longer than others.
            using var first = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            for (int k = 0; k < 60; k++)
                try { first.GetStringAsync("http://127.0.0.1:18999/").GetAwaiter().GetResult(); break; }
                catch { Thread.Sleep(250); }
            Thread.Sleep(500);
        }

        int pid = java?.Id ?? Environment.ProcessId;
        box.Begin("Live", "live", DateTime.Now, pid, java != null);
        int total2 = 0;
        using var http = new HttpClient();
        var cpu0 = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        System.Diagnostics.Process? child = null;
        for (int i = 0; i < 8; i++)
        {
            if (java != null)
                await0(Task.WhenAll(Enumerable.Range(0, 3000).Select(async _ => // enough waste for its small memory to need tidying up every second
                {
                    try
                    {
                        await http.GetStringAsync("http://127.0.0.1:18999/");
                    }
                    catch
                    {
                    }
                })));
            if (i == 4)
                child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping", "-n 3 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            var s = new Second
            {
                At = i
            };
            box.Look(s, m0);
            Thread.Sleep(java != null ? 500 : 1000);
            total2 += s.Pause;
        }

        var tape = box.Copy()!;
        Is(tape.Count >= 6, "live seconds " + tape.Count);
        Is(Enumerable.Range(0, tape.Count).Any(i => tape[i].Started.Any(n => n.Equals("ping", StringComparison.OrdinalIgnoreCase))), "sees a program start: " + string.Join(",", tape.Names));
        Console.WriteLine("busiest: " + string.Join(", ", Enumerable.Range(0, tape.Count).SelectMany(i => tape[i].Programs).GroupBy(p => p.Name).Select(g => $"{g.Key} {g.Max(p => p.Cpu):0.0}%").Take(6)) + $" · drivers up to {Enumerable.Range(0, tape.Count).Max(i => tape.Value("driver", i))}%");
        if (java != null)
        {
            using var jv = new JavaPauses(java.Id);
            jv.Take();
            Is(jv.Source == "stops", "Java counters: " + jv.Source);
            Console.WriteLine($"Java stood still {total2} ms in total, by {jv.Source}");
            Is(total2 > 0, "Java pauses seen");
            java.Kill();
        }

        var tb = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
            Processes.All();
        Console.WriteLine($"one look at all programs: {tb.Elapsed.TotalMilliseconds / 20:0.0} ms");
        Is(new BlackBox().End(out _) == null, "nothing recorded, nothing kept");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    static void await0(Task t) => t.GetAwaiter().GetResult();
}
