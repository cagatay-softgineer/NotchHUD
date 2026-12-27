using System.Text;

namespace NotchHUD;
static class ApplyTestsMain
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

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Config.ReadOnly = false;
        string root = Path.Combine(Log.Folder, "t");
        foreach (var d in new[]
        {
            root,
            Path.Combine(Log.Folder, "backups")
        }

        )
            if (Directory.Exists(d))
                Directory.Delete(d, true);
        File.Delete(Path.Combine(Log.Folder, "applied.json"));
        File.Delete(Path.Combine(Log.Folder, "applied.json.bak"));
        GameWriter.Forget();
        // ---- every format, on this PC's real files, in memory only: each step of each setting is written and read back
        int files = 0, writes = 0, skipped = 0;
        foreach (var g in GameLibrary.All())
        {
            if (g.Profile is not { } p || GameLibrary.Read(g)is not { } s)
                continue;
            foreach (var f in s.Files)
            {
                files++;
                string text = File.ReadAllText(f);
                var before = GameLibrary.Parse(p.Format, text);
                foreach (var(def, raw)in s.Items.Where(i => before.ContainsKey(i.Def.Key)))
                    foreach (var step in def.Steps)
                    {
                        var t = GameWriter.Replace(p.Format, text, new() { [def.Key] = step.raw });
                        if (t == null)
                        {
                            skipped++;
                            continue;
                        }

                        writes++;
                        var after = GameLibrary.Parse(p.Format, t);
                        Is(after.Count == before.Count && after[def.Key] == step.raw && after.All(x => x.Key.Equals(def.Key, StringComparison.OrdinalIgnoreCase) || before[x.Key] == x.Value), $"{g.Name} {def.Key} -> {step.raw}: {after.GetValueOrDefault(def.Key)}");
                        if (before[def.Key] == step.raw)
                            Is(t == text, $"{g.Name} {def.Key}: same value leaves the text alone");
                        Is(GameWriter.Replace(p.Format, t, new() { [def.Key] = before[def.Key] }) == text, $"{g.Name} {def.Key}: and back");
                    }
            }
        }

        Console.WriteLine($"{files} real files, {writes} values written in memory, {skipped} left alone");
        bool none = files == 0; // a PC without a single known game that was played
        if (none) Console.WriteLine("no game with settings on this PC: only the made-up files are tried");
        else Is(writes >= files, "real files looked at");
        // ---- all formats of the list with made-up files
        var forms = new Dictionary<string, string>
        {
            ["valve"] = "\"video.cfg\"\n{\n\t\"setting.a\"\t\t\"1\"\n\t\"setting.ab\"\t\t\"1\"\n}\n",
            ["ini"] = "[X]\r\n; a=0\r\na=1\r\nab=1\r\n[Y]\r\nb=2\r\n",
            ["colon"] = "a:1\nab:1\nkey_a:x\n",
            ["cfg"] = "seta a \"1\"\nseta ab \"1\"\nbind A \"a\"\n",
            ["xml"] = "<S><g><a value=\"1\" /><ab value=\"1\" /></g><h><c>1</c></h></S>"
        };
        foreach (var(fmt, text)in forms)
        {
            string key = fmt == "valve" ? "setting.a" : "a";
            var t = GameWriter.Replace(fmt, text, new() { [key] = "7" })!;
            var v = GameLibrary.Parse(fmt, t);
            Is(v[key] == "7" && v[fmt == "valve" ? "setting.ab" : "ab"] == "1" && t.Length == text.Length, fmt + ": only the one value");
            Is(GameWriter.Replace(fmt, text, new() { ["nope"] = "7" }) == null, fmt + ": unknown key refused");
        }

        Is(GameLibrary.Parse("xml", GameWriter.Replace("xml", forms["xml"], new() { ["c"] = "9" })!)["c"] == "9", "xml text value");
        Is(GameWriter.Replace("other", "a=1", new() { ["a"] = "2" }) == null, "unknown format refused");
        Is(GameWriter.Like("144.000000", "90") == "90.000000" && GameWriter.Like("60", "90") == "90", "number as the game writes it");
        // ---- a whole round: Portal 2 (one file) and Minecraft (two files)
        FoundGame Game(string id, string key, Dictionary<string, string> f, GameInfo? info = null)
        {
            string dir = Path.Combine(root, Guid.NewGuid().ToString("N")[..8]);
            foreach (var(n, t)in f)
            {
                string p = Path.Combine(dir, n);
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                File.WriteAllText(p, t, new UTF8Encoding(n.EndsWith("BOM")));
            }

            return new FoundGame
            {
                Name = "Test " + id,
                Key = key,
                Folder = dir,
                Installed = true,
                Info = info ?? new GameInfo
                {
                    Name = id,
                    Profile = id,
                    Exe =
                    {
                        key
                    }
                }
            };
        }

        string video = "\"video.cfg\"\r\n{\r\n\t\"setting.gpu_level\"\t\t\"3\"\r\n\t\"setting.gpu_mem_level\"\t\t\"2\"\r\n\t\"setting.mat_vsync\"\t\t\"1\"\r\n\t\"setting.defaultres\"\t\t\"2560\"\r\n\t\"setting.defaultresheight\"\t\t\"1440\"\r\n}\r\n";
        var pg = Game("portal2", "portal2x", new() { ["portal2/cfg/video.txt"] = video });
        string pf = Path.Combine(pg.Folder, "portal2/cfg/video.txt");
        byte[] old = File.ReadAllBytes(pf);
        var rig = new Rig("Radeon RX 570 Series", 4096, "AMD Ryzen 7 9800X3D", 32, 144, 2560, 1440);
        var hist = Enumerable.Range(0, 3).Select(i => new SessionRecord { Exe = "portal2x", Game = "P", Start = new DateTime(2026, 12, 1).AddDays(i), Seconds = 1800, Avg = 60, Low1 = 40, Limit = "GPU", AvgGpuLoad = 98, PeakVramMB = 4050 }).ToList();
        GameAdvice Ask(FoundGame g) => GameAdvisor.For(g, GameLibrary.Read(g), rig, hist, "Balanced");
        var ad = Ask(pg);
        Is(ad.Todo.Any() && ad.Todo.All(t => t.Key.Length > 0 && t.Raw.Length > 0), "advice says how to write it: " + string.Join(", ", ad.Todo.Select(t => t.Name + " " + t.Now + ">" + t.Want + " [" + t.Raw + "]")));
        Is(GameWriter.Refusal(pg) == "", "may be written");
        var(done, why) = GameWriter.Apply(pg, ad.Todo.ToList(), new DateTime(2026, 12, 26, 1, 0, 0));
        Is(done != null && why == "", "applied: " + why);
        var now = GameLibrary.Read(pg)!;
        Is(ad.Todo.All(t => now.Items.Any(i => i.Def.Key == t.Key && i.Raw == t.Raw)), "file has the new values");
        Is(File.ReadAllBytes(done!.Files[0].Backup).SequenceEqual(old), "copy is the old file");
        Is(!File.Exists(pf + ".notchhud"), "nothing left behind");
        Is(GameWriter.Apply(pg, ad.Todo.ToList(), DateTime.Now).Trouble.Contains("no longer set"), "stale advice refused");
        GameWriter.Forget();
        var last = GameWriter.Last("portal2x")!;
        Is(last.Text == done.Text, "remembered on disk");
        Is(GameWriter.Undo(last, pg) == "" && File.ReadAllBytes(pf).SequenceEqual(old), "undo gives the very same file");
        Is(GameWriter.Last("portal2x") == null, "nothing left to undo");
        // the game wrote its file again in between
        ad = Ask(pg);
        (done, _) = GameWriter.Apply(pg, ad.Todo.ToList(), new DateTime(2026, 12, 26, 2, 0, 0));
        File.AppendAllText(pf, "// saved by the game\r\n");
        Is(GameWriter.Undo(done!, pg) == "" && GameLibrary.Read(pg)!.Items.First(i => i.Def.Key == "setting.gpu_level").Raw == "3" && File.ReadAllText(pf).EndsWith("// saved by the game\r\n"), "undo keeps what the game wrote");
        (done, _) = GameWriter.Apply(pg, Ask(pg).Todo.ToList(), new DateTime(2026, 12, 26, 3, 0, 0));
        string k0 = done!.Settings[0].Key;
        File.WriteAllText(pf, GameWriter.Replace("valve", File.ReadAllText(pf), new() { [k0] = "1" })!);
        string un = GameWriter.Undo(done, pg);
        Is(un.StartsWith("|") || done.Settings[0].To == "1" || done.Settings[0].From == "1", "own change since then is kept: " + un);
        File.WriteAllBytes(pf, old);
        File.SetAttributes(pf, FileAttributes.ReadOnly);
        Is(GameWriter.Apply(pg, Ask(pg).Todo.ToList(), DateTime.Now).Trouble.Contains("write-protected"), "write protection respected");
        File.SetAttributes(pf, FileAttributes.Normal);
        using (File.Open(pf, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var(d2, w2) = GameWriter.Apply(pg, Ask(pg).Todo.ToList(), DateTime.Now);
            Is(d2 == null && w2.Length > 5 && File.Exists(pf), "file in use: " + w2);
        }

        Is(File.ReadAllBytes(pf).SequenceEqual(old), "and untouched");
        var hostile = new SettingAdvice("Shader detail", "Very high", "High", -1, "")
        {
            Key = "setting.gpu_level",
            Raw = "2\"\n\"evil\" \"1"
        };
        Is(GameWriter.Apply(pg, new() { hostile }, DateTime.Now).Trouble.Contains("cannot be written"), "strange values refused");
        // anti-cheat
        Is(GameWriter.Refusal(new FoundGame { Name = "x", Key = "x", Info = new GameInfo { Profile = "portal2", Protected = true } }).Contains("anti-cheat"), "listed anti-cheat");
        Directory.CreateDirectory(Path.Combine(pg.Folder, "bin", "EasyAntiCheat"));
        Is(GameWriter.Refusal(pg).Contains("anti-cheat") && GameWriter.Apply(pg, Ask(pg).Todo.ToList(), DateTime.Now).Done == null, "found anti-cheat");
        Is(GameList.Current.Games.Where(g => g.Name is "Counter-Strike 2" or "Fortnite" or "VALORANT" or "PUBG: BATTLEGROUNDS" or "Left 4 Dead 2").All(g => g.Protected), "the list protects them");
        // Minecraft: two files, one with its own marks
        var mc = Game("minecraft", "Minecraft", new() { ["options.txt"] = "version:3955\nrenderDistance:32\ngraphicsMode:2\nmaxFps:60\nlang:tr_tr\nkey_key.jump:key.keyboard.space\n", ["config/iris.properties"] = "#Sat\nenableShaders=true\nshaderPack=x.zip\n" });
        var mh = hist.Select(r => new SessionRecord { Exe = "Minecraft", Game = mc.Name, Start = r.Start, Seconds = 1800, Avg = 30, Low1 = 20, Limit = "GPU", AvgGpuLoad = 98, PeakVramMB = 3000 }).ToList();
        var ma = GameAdvisor.For(mc, GameLibrary.Read(mc), rig, mh, "Balanced");
        Is(ma.Todo.Count() >= 2, "advice for both files: " + string.Join(", ", ma.Todo.Select(t => t.Name)));
        var(md, mw) = GameWriter.Apply(mc, ma.Todo.ToList(), new DateTime(2026, 12, 26, 4, 0, 0));
        Is(md is { Files.Count: 2 } || mw.Contains("running"), "two files written: " + mw);
        if (md != null)
        {
            Is(File.ReadAllText(Path.Combine(mc.Folder, "options.txt")).Contains("key_key.jump:key.keyboard.space") && File.ReadAllText(Path.Combine(mc.Folder, "config/iris.properties")).Contains("enableShaders=false"), "other lines kept");
            Is(GameWriter.Undo(md, mc) == "" && File.ReadAllText(Path.Combine(mc.Folder, "config/iris.properties")).Contains("enableShaders=true"), "both put back");
        }

        // encodings
        foreach (Encoding e in new Encoding[]
        {
            new UTF8Encoding(true),
            new UnicodeEncoding(false, true),
            new UnicodeEncoding(true, true),
            Encoding.Latin1
        }

        )
        {
            var eg = Game("portal2", "portal2x", new() { ["portal2/cfg/video.txt"] = "" });
            string ef = Path.Combine(eg.Folder, "portal2/cfg/video.txt");
            File.WriteAllText(ef, video.Replace("video.cfg", "vidéo.cfg"), e);
            byte[] was = File.ReadAllBytes(ef);
            var(ed, ew) = GameWriter.Apply(eg, Ask(eg).Todo.ToList(), new DateTime(2026, 12, 26, 5, 0, 0));
            byte[] isNow = File.ReadAllBytes(ef);
            Is(ed != null && isNow.Length == was.Length && isNow.Zip(was).Count(x => x.First != x.Second) <= ed.Settings.Count * 2, $"{e.WebName}: only the values differ {ew}");
        }

        // window
        Application.EnableVisualStyles();
        using (var f = new GamesForm(new Config(), rig, ("", ""), () =>
        {
        }))
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-4000, -4000);
            f.ShowInTaskbar = false;
            f.Show();
            for (int i = 0; i < 100 && f.Listed == 0; i++)
            {
                Application.DoEvents();
                Thread.Sleep(50);
            }

            Is(f.Listed > 0 || none, "window lists " + f.Listed);
        }

        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
