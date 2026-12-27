using System.Diagnostics;
using System.Text.Json.Nodes;

namespace NotchHUD;
static class ThreeTestsMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            if (bad < 40)
                Console.WriteLine("FAIL " + w);
        }
    }

    static SessionRecord R(string g, DateTime at, float fps, Action<SessionRecord>? m = null)
    {
        var r = new SessionRecord
        {
            Game = g,
            Exe = g.ToLower().Replace(" ", ""),
            Start = at,
            Seconds = 3600,
            Avg = fps,
            Low1 = fps * .6f,
            Limit = "GPU",
            AvgGpuLoad = 97,
            PeakVramMB = 3000,
            VramTotalMB = 4096,
            Cpu = "C",
            Gpu = "Radeon RX 570 Series",
            MaxCpuTemp = 70,
            MaxGpuTemp = 75,
            Smoothness = 80,
            Driver = "1"
        };
        m?.Invoke(r);
        return r;
    }

    static T Do<T>(Func<Task<T>> f) => Task.Run(f).GetAwaiter().GetResult();
    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        var rnd = new Random(11);
        Console.WriteLine("-- arranging cards: whatever is done, the arrangement stays sound");
        var starts = new List<(CockpitPlan p, string n)>();
        foreach (var(sz, n)in new[]
        {
            (new Size(2560, 1440), "wide"),
            (new Size(1280, 720), "small"),
            (new Size(1080, 1920), "tall")
        }

        )
            foreach (var t in new[]
            {
                "Glass",
                "Matrix",
                "Cyberpunk",
                "Amber",
                "Aurora",
                "Nord"
            }

            )
            {
                using var v = new CockpitView();
                v.Setup(sz, t, true);
                Is(v.Plan.Sound(), $"standard {n} {t} is sound");
                Is(v.Kind == n, "kind " + v.Kind);
                starts.Add((v.Plan.Copy(), $"{n} {t}"));
            }

        string[] ids = CockpitPlan.Cards.Select(c => c.Id).ToArray();
        int did = 0, moved = 0, tries = 0;
        foreach (var(p0, n)in starts)
            for (int run = 0; run < 25; run++)
            {
                var p = p0.Copy();
                for (int k = 0; k < 40; k++)
                {
                    var x = p.Cells[rnd.Next(p.Cells.Count)].Id;
                    var y = p.Cells[rnd.Next(p.Cells.Count)].Id;
                    string was = p.ToString();
                    bool r;
                    int w = rnd.Next(5);
                    switch (w)
                    {
                        case 0:
                            tries++;
                            r = p.MoveEdge(x, (Side)rnd.Next(4), (float)rnd.NextDouble() * p.Rows);
                            if (r)
                                moved++;
                            break;
                        case 1:
                            r = p.Swap(x, y);
                            break;
                        case 2:
                            r = p.Hide(x);
                            break;
                        case 3:
                            r = p.Move(x, y, (Side)rnd.Next(4));
                            break;
                        default:
                            r = p.Add(ids[rnd.Next(ids.Length)]);
                            break;
                    }

                    if (r)
                        did++;
                    else
                        Is(p.ToString() == was, "a refused change changes nothing: " + w);
                    if (!p.Sound())
                    {
                        Is(false, $"{n}: unsound after {w} on {x}: {was} -> {p}");
                        break;
                    }
                }

                Is(p.Cells.Count > 0 && CockpitPlan.Read(p.ToString(), p.Rows)?.ToString() == p.ToString(), "comes back from the settings");
            }

        Console.WriteLine($"{did} changes to arrangements, {moved} of {tries} edges moved");
        Is(did > 5000 && moved > 500, "enough was possible");
        foreach (string s in new[]
        {
            "",
            "hero",
            "hero 0 0 4",
            "hero 0 0 4 x",
            "hero 0 0 40 4",
            "hero 0 0 4 4|hero 4 0 4 4",
            "evil 0 0 4 4",
            "hero 0 0 4 4|cpu 2 2 4 4",
            "hero NaN 0 4 4",
            new string ('x', 3000)
        }

        )
            Is(CockpitPlan.Read(s, 12) == null, "refused: " + (s.Length > 30 ? "long" : s));
        {
            var p = starts[0].p.Copy();
            float area(CockpitPlan q) => q.Cells.Sum(c => c.W * c.H);
            float whole = area(p);
            p.Hide("timeline");
            Is(Math.Abs(area(p) - whole) < .1, "its room is used by the neighbours");
            p.Add("timeline");
            Is(p.Find("timeline") != null && Math.Abs(area(p) - whole) < .1, "and shared again");
        }

        // drawn at every size with extra cards and with the player's own arrangement
        foreach (var sz in new[]
        {
            new Size(1024, 768),
            new Size(1366, 768),
            new Size(1920, 1080),
            new Size(3440, 1440),
            new Size(800, 1280)
        }

        )
            foreach (var th in Theme.AccentNames)
            {
                using var v = new CockpitView();
                var d = CockpitPreview.Social(CockpitPreview.Sample(rnd.Next(2) == 0));
                v.Setup(sz, th, d.InGame, null, d.Extra);
                using var b = new Bitmap(sz.Width, sz.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                v.Draw(b, d, true, true, 1);
                d.Track = Track.None;
                d.Voice = VoiceRoom.None;
                d.Stream = StreamState.None;
                v.Draw(b, d, false, true, 2);
                Is(new[] { "media", "voice", "stream" }.All(i => v.Boxes().Any(x => x.id == i)), "extra cards at " + sz);
                using var ed = new CockpitEditor(v, "G", false, () =>
                {
                });
                using var g = Graphics.FromImage(b);
                ed.Draw(g);
            }

        // the editor with the mouse
        {
            using var v = new CockpitView();
            v.Setup(new Size(2560, 1440), "Glass", true);
            int n = 0;
            using var ed = new CockpitEditor(v, "Game", false, () => n++);
            using var b = new Bitmap(2560, 1440);
            using var g = Graphics.FromImage(b);
            ed.Draw(g);
            PointF Mid(string id)
            {
                var r = v.Place(ed.Plan.Find(id)!);
                return new(r.X + r.Width / 2, r.Y + r.Height / 2);
            }

            var from = Mid("cpu");
            var to = Mid("gpu");
            float x0 = ed.Plan.Find("cpu")!.X;
            ed.Down(from);
            ed.Move(to);
            ed.Draw(g);
            ed.Up();
            Is(ed.Plan.Find("gpu")!.X == x0, "swapped by dragging");
            var r1 = v.Place(ed.Plan.Find("hero")!);
            float w0 = ed.Plan.Find("hero")!.W;
            ed.Down(new(r1.Right, r1.Y + r1.Height / 2));
            ed.Move(new(r1.Right + 150, r1.Y + 50));
            ed.Up();
            Is(ed.Plan.Find("hero")!.W > w0, "wider by its edge");
            ed.Draw(g);
            ed.Down(new(40, 30));
            Is(ed.Done == "save" && ed.Plan.Sound(), "done: " + ed.Done);
        }

        Console.WriteLine("-- weekly report");
        var mon = new DateTime(2026, 12, 14);
        var wk = new List<SessionRecord>
        {
            R("Arena", mon.AddDays(-5).AddHours(20), 100),
            R("Arena", mon.AddDays(-20).AddHours(20), 100),
            R("Arena", mon.AddHours(20), 120, r => r.Smoothness = 90),
            R("Racer", mon.AddDays(5).AddHours(23.5), 60, r => r.Smoothness = 40),
            R("Arena", mon.AddDays(7), 999),
            R("Arena", mon.AddDays(1), 50, r => r.Kind = "benchmark")
        };
        var w1 = Week.Of(mon.AddDays(3), wk);
        Is(w1.Monday == mon && w1.Sessions == 2 && Math.Abs(w1.Hours - 2) < .01 && Math.Abs(w1.HoursBefore - 1) < .01, $"week {w1.Sessions} {w1.Hours}");
        Is(Math.Abs(w1.Days[5] - .5) < .01 && Math.Abs(w1.Days[6] - .5) < .01 && Math.Abs(w1.Days[0] - 1) < .01, "over midnight: both days");
        Is(w1.Best!.Game == "Arena" && w1.Roughest!.Game == "Racer" && w1.Games[0].Before is> 99 and < 101 || w1.Games[1].Before > 99, "best, roughest, before");
        Is(Week.MondayOf(new DateTime(2026, 12, 20)) == mon && Week.MondayOf(mon) == mon, "a week starts on Monday");
        Is(Week.Of(new DateTime(2020, 1, 1), wk).Sessions == 0, "empty week");
        foreach (var th in Theme.AccentNames)
        {
            using var p1 = w1.Draw(th);
            using var p2 = Week.Of(new DateTime(2020, 1, 1), wk).Draw(th);
            Is(p1.Width == 1200, "picture");
        }

        Console.WriteLine("-- upgrade");
        var rig = new Rig("Radeon RX 570 Series", 4096, "C", 32, 165, 2560, 1440);
        var day = new DateTime(2026, 11, 1);
        List<SessionRecord> Many(string g, float fps, Action<SessionRecord>? m = null) => Enumerable.Range(0, 8).Select(i => R(g, day.AddDays(i), fps, m)).ToList();
        var u = Upgrades.For(Many("A", 50), rig, _ => "Balanced");
        Is(u.Level == 2 && u.Verdict.Contains("graphics card") && u.Cards.Count > 5 && u.Cards.Any(c => c.Reached == 1) && u.Cards[0].Times >= 1.3, "card holds back: " + u.Verdict);
        Is(Upgrades.For(Many("A", 300), rig, _ => "Balanced")is { Level: 0 } fine && fine.Verdict.Contains("Nothing needs") && fine.Cards.Count == 0, "fast enough: nothing");
        Is(Upgrades.For(Many("A", 50, r =>
        {
            r.Limit = "CPU";
            r.AvgGpuLoad = 60;
        }), rig, _ => "Balanced")is { } cp && cp.Verdict.Contains("processor") && cp.Cards.Count == 0, "processor");
        Is(Upgrades.For(Many("A", 50, r => r.Limit = "Cap"), rig, _ => "Balanced").Level == 0, "a cap is no reason");
        Is(Upgrades.For(Many("A", 50).Take(2).ToList(), rig, _ => "Balanced").Verdict.Contains("little more"), "too little");
        Is(Upgrades.For(Many("A", 50), rig with { Gpu = "NVIDIA GeForce RTX 3060 Laptop GPU" }, _ => "Balanced").Verdict.Contains("little more"), "other parts do not count");
        var full = Upgrades.For(Many("A", 50, r => r.PeakVramMB = 4000), rig, _ => "Balanced");
        Is(full.Parts.First(p => p.Part == "Video memory").Level == 2, "video memory");
        using (var f = new UpgradeForm(u))
        {
            _ = f.Handle;
        }

        Console.WriteLine("-- updates found in the sessions");
        var up = new List<SessionRecord>();
        for (int i = 0; i < 16; i++)
            up.Add(R("Arena", day.AddDays(i), i < 8 ? 100 + rnd.Next(4) : 60 + rnd.Next(4), r =>
            {
                r.Driver = i < 8 ? "1.0" : "2.0";
                r.Windows = i < 4 ? "26100.1" : "26100.2";
                r.Build = i < 12 ? "500" : "501";
            }));
        var found = Changes.FoundIn(up);
        Is(found.Count(c => c.Kind == "driver") == 1 && found.Count(c => c.Kind == "windows") == 1 && found.Count(c => c.Kind == "game") == 1, "found: " + string.Join(" | ", found.Select(c => c.Text)));
        var dv = Changes.Judge(found.First(c => c.Kind == "driver"), up, found);
        Is(dv.State == 3, "driver made it worse: " + dv.Text);
        var mods = new List<SessionRecord>
        {
            R("Pack", day, 100, r =>
            {
                r.Exe = "Minecraft";
                r.Build = "312 mods, aaaaaa";
            }),
            R("Pack", day.AddDays(1), 100, r =>
            {
                r.Exe = "Minecraft";
                r.Build = "312 mods, bbbbbb";
            }),
            R("Pack", day.AddDays(2), 100, r =>
            {
                r.Exe = "Minecraft";
                r.Build = "315 mods, cccccc";
            })
        };
        Is(string.Join("|", Changes.FoundIn(mods).Select(c => c.Text)) == "Mods updated|Mods changed: 312 → 315", "mods: " + string.Join("|", Changes.FoundIn(mods).Select(c => c.Text)));
        Config.ReadOnly = false;
        foreach (var f in new[]
        {
            "told.json",
            "history.json"
        }

        )
            File.Delete(Path.Combine(Log.Folder, f));
        foreach (var r in History.All().ToList())
            History.All().Remove(r);
        foreach (var r in up)
        {
            r.Start = DateTime.Now.AddDays(-20).AddDays((r.Start - day).TotalDays);
            History.All().Add(r);
        }

        Learner.TakeNews();
        Learner.StudyNow(History.Snapshot());
        var nw = Learner.TakeNews();
        Is(nw is { good: false } n1 && n1.title.Contains("driver"), "told about the driver: " + nw?.title);
        Learner.StudyNow(History.Snapshot());
        var again = Learner.TakeNews();
        Is(again == null || !again.Value.title.Contains("Graphics driver"), "only once: " + again?.title);
        Console.WriteLine("-- game mode on disk: what a crash left is put back only when it is still so");
        File.WriteAllText(Path.Combine(Log.Folder, "gamemode.json"), """{"Game":"x","Power":"00000000-0000-0000-0000-000000000000","PowerSet":"11111111-1111-1111-1111-111111111111","SoundSet":"other","Sound":"y"}""");
        string plan = Power.Active();
        GameMode.End();
        Is(Power.Active() == plan && !File.Exists(Path.Combine(Log.Folder, "gamemode.json")), "changed since: left alone");
        Console.WriteLine("-- old settings files, and odd ones");
        foreach (string js in new[]
        {
            "{}",
            """{"Mode":null,"GameModes":{"a":null},"CockpitPlans":null,"Twitch":null,"ObsPort":-1,"Language":"xx","PhonePort":5}""",
            """{"Mode":{"Theme":"Nope"},"Language":"tr"}"""
        }

        )
        {
            var c = System.Text.Json.JsonSerializer.Deserialize<Config>(js)!;
            c.Upgrade();
            Is(c.Mode != null && c.GameModes.Count == 0 && c.CockpitPlans != null && c.ObsPort == 4455 && c.PhonePort == 8787 && c.Mode!.Theme == "" && c.Language is "" or "tr", "settings " + js);
        }

        Console.WriteLine("-- sharing, with the real server on this PC");
        int port = 18788;
        string db = Path.Combine(Log.Folder, "srv.db");
        foreach (var f in Directory.GetFiles(Log.Folder, "srv.db*"))
            File.Delete(f);
        using var srv = Process.Start(new ProcessStartInfo("python", $"-u \"{a[0]}/server/notchhud_server.py\" --host 127.0.0.1 --port {port} --data \"{db}\"") { UseShellExecute = false, CreateNoWindow = true })!;
        try
        {
            string url = $"http://127.0.0.1:{port}";
            using var h = new HttpClient();
            for (int i = 0; i < 50; i++)
                try
                {
                    h.GetStringAsync(url + "/v1/hello").Wait();
                    break;
                }
                catch
                {
                    Thread.Sleep(100);
                }

            var cf = new Config
            {
                CommunityUrl = url
            };
            Is(Community.Url(cf) == url && Community.Url(new Config { CommunityUrl = "http://evil.example" }) == "" && Community.Url(new Config { CommunityUrl = "https://ok.example/" }) == "https://ok.example" && Community.Url(new Config()) == "https://notchhud.dreamywizards.com", "addresses");
            var hist = Enumerable.Range(0, 3).Select(i => new SessionRecord { Exe = "cs2", Game = "cs2", Seconds = 1000, Avg = 200 + i, Low1 = 90, Limit = "GPU", Cpu = "", Gpu = "G", Start = day.AddDays(i) }).Append(new SessionRecord { Exe = "secretproject", Game = "My secret project", Seconds = 1000, Avg = 100, Low1 = 50, Cpu = "", Gpu = "G" }).ToList();
            var b = new BenchResult
            {
                Graphics = 900,
                Single = 800,
                Multi = 700,
                Memory = 600,
                Drive = 500
            };
            b.Sum();
            var msg = Community.Message("a".PadLeft(30, 'b'), b, hist, "C (R) “x” | <b>", "G", 31.2f, true);
            string mj = msg.ToJsonString();
            Is(!mj.Contains("secret") && !mj.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase) && !mj.Contains(Environment.MachineName) && !mj.Contains("2026"), "nothing personal is sent: " + mj);
            Is(msg["games"]!.AsArray().Count == 1, "only known games");
            string e = Do(() => Community.Send(url, msg));
            Is(e == "", "sent " + e);
            for (int i = 0; i < 4; i++)
            {
                var o = new BenchResult
                {
                    Graphics = 1000 + i * 100,
                    Single = 900,
                    Multi = 900,
                    Memory = 900,
                    Drive = 900
                };
                o.Sum();
                Is(Do(() => Community.Send(url, Community.Message(("c" + i).PadLeft(30, 'd'), o, hist, "C2", "G", 16, true))) == "", "others");
            }

            var al = Do(() => Community.Ask(url, "C2", "G", new[] { "Counter-Strike 2" }));
            Is(al.Count["all"] == 5 && al.Count["gpu"] == 5 && al.Count["both"] == 4 && al.Groups["gpu"]["graphics"].P50 == 1100 && al.Cards.Count == 1 && al.Games["Counter-Strike 2"].SameCard is { N: 5 }, "compared " + al.Count["all"]);
            Is(Do(() => Community.Forget(url, "a".PadLeft(30, 'b'))) == "" && Do(() => Community.Ask(url, "C2", "G", Array.Empty<string>())).Count["all"] == 4, "deleted");
        }
        finally
        {
            srv.Kill();
            srv.WaitForExit();
        }

        Is(Do(() => Community.Send($"http://127.0.0.1:{port}", new JsonObject())).Contains("cannot be reached"), "server gone: said so");
        Console.WriteLine("-- benchmark, short");
        {
            var bs = Stopwatch.StartNew();
            var parts = new List<string>();
            var r = Bench.Run("c", "g", 32, (p, _) =>
            {
                if (p.Length > 0)
                    parts.Add(p);
            }, default, quick: true);
            Is(r.Total > 50 && r.Single > 50 && r.Multi > 50 && r.Memory > 50 && r.Graphics > 5 && r.Drive > 0 && /* other suites use the drive at the same time */ parts.Count == 5, $"quick benchmark {r.Total}: {r.Single} {r.Multi} {r.Memory} {r.Graphics} {r.Drive} {r.Remark}");
            using var cts = new CancellationTokenSource(400);
            try
            {
                Bench.Run("c", "g", 32, (_, _) =>
                {
                }, cts.Token);
                Is(false, "should stop");
            }
            catch (OperationCanceledException)
            {
                ok++;
            }

            Is(!File.Exists(Path.Combine(Log.Folder, "bench.tmp")), "its file is gone");
            Console.WriteLine($"short run and stop: {bs.Elapsed.TotalSeconds:0.0} s");
        }

        Console.WriteLine("-- languages: the engine, with a small made-up language");
        var lf = new LanguageFile
        {
            Name = "Test",
            Months = Enumerable.Range(1, 12).Select(i => "Ay" + i).ToArray(),
            ShortMonths = Enumerable.Range(1, 12).Select(i => "A" + i).ToArray(),
            Days = Enumerable.Range(0, 7).Select(i => "Gün" + i).ToArray(),
            ShortDays = Enumerable.Range(0, 7).Select(i => "G" + i).ToArray(),
            Text = new()
            {
                ["Memory"] = "Bellek",
                ["Video memory"] = "Görüntü belleği",
                ["Graphics card"] = "Ekran kartı",
                ["is full"] = "dolu",
                ["{0} is busy"] = "{0} meşgul",
                ["{0} FPS average"] = "ortalama {0} FPS",
                ["1% low"] = "en düşük %1",
                ["Stutter"] = "Takılma",
                ["{0} of {1} sessions"] = "{1} oturumun {0} tanesi",
                ["{0} was busy: {1}% of the processor"] = "{0} meşguldü: işlemcinin %{1} kadarı",
                ["Limited"] = "sınırlı"
            }
        };
        L.Use(lf, "tr");
        Is(L.T("Memory") == "Bellek" && L.T("MEMORY") == "BELLEK" && L.T("VIDEO MEMORY") == "GÖRÜNTÜ BELLEĞİ" && L.T("LIMITED") == "SINIRLI", "words " + L.T("VIDEO MEMORY"));
        Is(L.T("144 FPS average · 1% low") == "ortalama 144 FPS · en düşük %1", "pieces: " + L.T("144 FPS average · 1% low"));
        Is(L.T("•  chrome is busy") == "•  chrome meşgul" && L.T("3 of 5 sessions") == "5 oturumun 3 tanesi" && L.T("sync was busy: 14% of the processor") == "sync meşguldü: işlemcinin %14 kadarı", "filled in");
        Is(L.T("Counter-Strike 2") == "Counter-Strike 2" && L.T("") == "" && L.T(null) == "" && L.T("12:30") == "12:30", "unknown stays");
        Is(new DateTime(2026, 3, 5).ToString("dddd d MMMM", L.Dates) == "Gün4 5 Ay3" && $"{new DateTime(2026, 3, 5):d MMM} {1.5:0.0}" == "5 A3 1.5", "dates, and numbers keep the point");
        Is(L.T(L.T("Memory")) == "Bellek", "twice does no harm");
        var ls = Stopwatch.StartNew();
        for (int i = 0; i < 200_000; i++)
            L.T(i % 300 + " FPS average");
        Is(ls.ElapsedMilliseconds < 1500, $"fast: {ls.ElapsedMilliseconds} ms for 200,000");
        L.Use("en");
        Is(L.T("Memory") == "Memory", "back to English");
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(Math.Min(bad, 99));
        return 0;
    }
}
