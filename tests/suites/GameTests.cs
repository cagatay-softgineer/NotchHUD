using System.Text.Json;

namespace NotchHUD;
static class GameTestsMain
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

    static readonly Rig Pc = new("Radeon RX 570 Series", 4096, "AMD Ryzen 7 9800X3D 8-Core Processor", 31.1f, 200, 2560, 1440);
    static SessionRecord Ses(string exe, float avg, string limit, float load, float vram = 2000, Dictionary<string, string>? set = null, int day = 1) => new()
    {
        Game = exe,
        Exe = exe,
        Start = new DateTime(2026, 12, day, 20, 0, 0),
        Seconds = 1800,
        Avg = avg,
        Low1 = avg * .6f,
        Limit = limit,
        AvgGpuLoad = load,
        PeakVramMB = vram,
        Settings = set
    };
    static GameSettings Set(params (SettingDef, string)[] x) => new(x.ToList(), new() { "f" }, DateTime.Now);
    static SettingDef D(string k, string v, int gpu = 0, int cpu = 0, int vram = 0, string role = "", int most = 0) => new()
    {
        Key = k,
        Name = k,
        Values = v,
        Gpu = gpu,
        Cpu = cpu,
        Vram = vram,
        Role = role,
        Most = most
    };
    static SettingAdvice Of(GameAdvice a, string n) => a.Items.First(i => i.Name == n);
    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        string repo = a[0];
        string json = File.ReadAllText(repo + "/games.json");
        var list = GameList.Current;
        // ---- the list
        Is(list.Games.Count > 110 && list.Power.Count > 150, "list ships in the program");
        Is(GameList.Parse(json) != null, "own list is accepted");
        Is(GameList.Parse("{}") == null && GameList.Parse("no") == null && GameList.Parse("[]") == null, "rubbish refused");
        Is(GameList.Parse(json + new string (' ', 1100000)) == null, "too large refused");
        foreach (var(evil, why)in new[]
        {
            ("{docs}/../../secret", "climbing out"),
            ("C:/Windows/win.ini", "absolute path"),
            ("{home}/x", "unknown place"),
            ("//server/share/x", "network path"),
            ("{docs}/a|C:/b", "second choice absolute"),
            ("{game}\\\\..\\\\x", "climbing with backslashes")
        }

        )
            Is(GameList.Parse(json.Replace("{game}/portal2/cfg/video.txt", evil)) == null, "path refused: " + why);
        Is(GameList.Parse(json.Replace("\"docfolder\": \"Borderlands 2\"", "\"docfolder\": \"..\"").Replace("\"docfolder\": \"Borderlands 2\"", "\"docfolder\": \"../x\"")) == null, "folder name cannot climb");
        Is(GameList.Parse(json.Replace("\"project\": \"FactoryGame\"", "\"project\": \"a/b\"")) == null, "project is one folder");
        Is(GameList.Parse(json.Replace("\"project\": \"FactoryGame\"", "\"project\": \"C:\"")) == null, "project is no drive");
        Is(!GameList.Accept(json), "same date is not newer");
        Is(!GameList.Accept(json.Replace("\"updated\": \"" + list.Updated, "\"updated\": \"2020-01-01")), "older refused");
        foreach (var g in list.Games)
        {
            Is(g.Profile == "" || list.Profiles.ContainsKey(g.Profile), "profile exists: " + g.Name);
            if (g.Profile == "unreal")
                Is(g.Project != "", "project known: " + g.Name);
            if (g.Profile == "willow")
                Is(g.DocFolder != "", "folder known: " + g.Name);
        }

        foreach (var(id, p)in list.Profiles)
            foreach (var s in p.Settings)
            {
                Is(s.Steps.Select(x => x.raw).Distinct().Count() == s.Steps.Length, $"steps differ: {id} {s.Key}");
                Is(s.Role is "cap" or "width" or "height" or "size" || s.Steps.Length >= 2, $"has steps: {id} {s.Key}");
                Is(s.Gpu is >= 0 and <= 3 && s.Cpu is >= 0 and <= 3 && s.Vram is >= 0 and <= 3, "cost range " + s.Key);
                foreach (var st in s.Steps)
                    Is(s.IndexOf(st.raw) >= 0 && s.NameOf(st.raw) == s.Steps[s.IndexOf(st.raw)].name, $"value reads back: {id} {s.Key} {st.raw}");
            }

        Is(list.Games.SelectMany(g => g.Exe).GroupBy(e => e.ToLower()).All(g => g.Count() == 1), "no exe twice");
        Is(list.Games.Where(g => g.Steam > 0).GroupBy(g => g.Steam).All(g => g.Count() == 1), "no Steam number twice");
        // ---- strength
        foreach (var(card, lo, hi)in new[]
        {
            ("Radeon RX 570 Series", 70f, 95f),
            ("NVIDIA GeForce GTX 1060 6GB", 100, 100),
            ("NVIDIA GeForce RTX 4070 Ti SUPER", 430, 460),
            ("NVIDIA GeForce RTX 4070", 320, 350),
            ("NVIDIA GeForce RTX 3050 Laptop GPU", 80, 95),
            ("AMD Radeon RX 7900 XTX", 550, 650),
            ("AMD Radeon RX 7900 XT", 450, 540),
            ("Intel(R) Arc(TM) B580 Graphics", 200, 280),
            ("Intel(R) UHD Graphics 770", 1, 20),
            ("AMD Radeon(TM) Graphics", 5, 30),
            ("AMD Radeon 780M Graphics", 40, 80),
            ("NVIDIA GeForce RTX 5090", 700, 1000),
            ("AMD Radeon RX 9070 XT", 450, 600),
            ("", 0, 0),
            ("Microsoft Basic Display Adapter", 0, 0)
        }

        )
            Is(list.PowerOf(card) >= lo && list.PowerOf(card) <= hi, $"{card} = {list.PowerOf(card)}");
        foreach (var(t, lo, hi)in new[]
        {
            ("Video Card Shader model 3.0. NVidia 7600, ATI X1600 or better", 0f, 0f),
            ("ATI X800, NVidia 6600 or better", 0, 0),
            ("GeForce GTX 1060 or Radeon RX 580", 95, 105),
            ("NVIDIA GeForce RTX 3060 (8GB VRAM) | AMD Radeon RX 6600XT (8GB VRAM)", 150, 230),
            ("4GB dedicated VRAM or better", 0, 0),
            ("", 0, 0)
        }

        )
            Is(list.PowerNeeded(t) >= lo && list.PowerNeeded(t) <= hi, $"needs '{t}' = {list.PowerNeeded(t)}");
        // ---- reading files
        string V(string f, string text, string k) => GameLibrary.Parse(f, text).GetValueOrDefault(k, "?");
        Is(V("valve", "\"video.cfg\"\n{\n\t\"setting.msaa_samples\"\t\t\"4\"\n}", "setting.msaa_samples") == "4", "valve");
        Is(V("ini", "[A]\r\n; c=1\r\nsg.ShadowQuality=2\r\nX=\"y\"\r\n", "sg.ShadowQuality") == "2" && V("ini", "X=\"y\"", "x") == "y" && V("ini", "; c=1", "c") == "?", "ini");
        Is(V("cfg", "seta r_vsync \"1\"\nset a \"b\"", "r_vsync") == "1", "cfg");
        Is(V("colon", "renderDistance:12\nlastServer:a:b", "renderDistance") == "12" && V("colon", "enableShaders=true", "enableShaders") == "true", "minecraft");
        Is(V("xml", "<S><g><ShadowQuality value=\"2\" /></g><t>kSettingLevel_High</t></S>", "ShadowQuality") == "2" && V("xml", "<S><t>kSettingLevel_High</t></S>", "t") == "kSettingLevel_High", "xml");
        Is(V("options", "{\"data\":[{\"group_name\":\"/g\",\"options\":[{\"name\":\"VSync\",\"value\":\"Off\"},{\"name\":\"RT\",\"value\":true}]}]}", "RT") == "True", "cyberpunk json");
        foreach (var f in new[]
        {
            "xml",
            "options"
        }

        )
        {
            bool threw = false;
            try
            {
                GameLibrary.Parse(f, "<<{");
            }
            catch
            {
                threw = true;
            }

            Is(threw, "damaged " + f + " is noticed by the reader");
        }

        Is(GameLibrary.GameDir("java -cp x net.main --username Bob --gameDir \"D:\\Packs\\My Pack\" --x") == @"D:\Packs\My Pack" && GameLibrary.GameDir("java --gameDir C:/a/b --y") == @"C:\a\b" && GameLibrary.GameDir("java \"--gameDir\" \"D:\\P Q\\\"") == @"D:\P Q" && GameLibrary.GameDir("java x") == "", "minecraft folder");
        // a damaged file on disk: no exception, no settings
        string tmp = Path.Combine(Log.Folder, "games-test");
        Directory.CreateDirectory(tmp + "/portal2/cfg");
        var pg = new FoundGame
        {
            Name = "P",
            Key = "portal2",
            Info = list.BySteam(620),
            Folder = tmp
        };
        File.WriteAllText(tmp + "/portal2/cfg/video.txt", "\"setting.mat_vsync\" \"1\"");
        Is(GameLibrary.Read(pg)?.Items.Count == 1, "reads a file");
        using (var hold = new FileStream(tmp + "/portal2/cfg/video.txt", FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            Is(GameLibrary.Read(pg) != null, "reads while the game has it open");
        using (var hold = new FileStream(tmp + "/portal2/cfg/video.txt", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Is(GameLibrary.Read(pg) == null, "locked: no settings, no crash");
        File.WriteAllText(tmp + "/portal2/cfg/video.txt", "");
        Is(GameLibrary.Read(pg) == null, "empty file");
        File.Delete(tmp + "/portal2/cfg/video.txt");
        Is(GameLibrary.Read(pg) == null, "no file");
        Directory.Delete(tmp, true);
        // values between and outside the steps
        var rd = list.Profiles["minecraft"].Settings.First(s => s.Key == "renderDistance");
        Is(rd.NameOf("2") == "2 chunks" && rd.NameOf("14") == "14 chunks" && rd.IndexOf("32") == rd.Steps.Length - 1, "numbers between steps " + rd.NameOf("2"));
        var sh = D("s", "0=Low;1=High");
        Is(sh.IndexOf("7") == -1 && sh.NameOf("7") == "7", "unknown code stays unknown");
        Is(D("s", "0.5=Half;1=Full").NameOf("1.000000") == "Full", "1.000000 is 1");
        // ---- advice
        var game = new FoundGame
        {
            Name = "G",
            Key = "g",
            Info = new GameInfo
            {
                Name = "G",
                Rec = new Needs
                {
                    Gpu = "GeForce GTX 1060",
                    Ram = "16 GB RAM"
                }
            }
        };
        var none = new List<SessionRecord>();
        var gfx = D("Shadows", "Low;Medium;High;Ultra", 3);
        var mid = D("Water", "Low;Medium;High", 2);
        var cpu = D("Crowd", "Low;Medium;High", 0, 3);
        var tex = D("Textures", "Low;Medium;High;Ultra", 0, 0, 3, "texture");
        var vs = D("V-Sync", "Off;On", role: "vsync");
        var now = Set((gfx, "Ultra"), (mid, "High"), (cpu, "High"), (tex, "High"), (vs, "On"));
        GameAdvice Go(GameSettings? s, List<SessionRecord> h, string goal = "Automatic", FoundGame? g = null, Rig? r = null) => GameAdvisor.For(g ?? game, s, r ?? Pc, h, goal);
        var x = Go(now, new() { Ses("g", 60, "GPU", 98) });
        Is(x.Measured && x.Level == 1 && Of(x, "Shadows").Dir == -1 && Of(x, "Crowd").Dir == 0 && x.Target == 90, "short, graphics card is the limit");
        Is(x.Items[0].Dir != 0 && x.Items[^1].Dir == 0, "changes come first");
        Is(x.Todo.All(t => t.Why.Length > 0), "each has a reason");
        x = Go(now, new() { Ses("g", 60, "CPU", 50) });
        Is(Of(x, "Crowd").Dir == -1 && Of(x, "Shadows").Dir == 0 && x.Verdict.Contains("processor"), "processor is the limit");
        x = Go(now, new() { Ses("g", 60, "Cap", 40) });
        Is(Of(x, "V-Sync").Want == "Off" && Of(x, "Shadows").Dir == 0, "capped: V-Sync");
        x = Go(Set((D("Frame limit", "", role: "cap"), "60")), new() { Ses("g", 60, "Cap", 40) });
        Is(Of(x, "Frame limit").Want == "90", "capped: limit raised");
        x = Go(Set((D("Frame limit", "", role: "cap"), "0")), new() { Ses("g", 60, "Cap", 40) });
        Is(x.Items.Count == 0, "limit 0 means none");
        x = Go(Set((gfx, "Low"), (mid, "Low")), new() { Ses("g", 200, "GPU", 97) });
        Is(x.Todo.Any() && x.Todo.All(t => t.Dir == 1) && x.Level == 0, "room: raise");
        x = Go(Set((gfx, "Low"), (mid, "Low"), (cpu, "Low")), new() { Ses("g", 100, "CPU", 45) });
        Is(Of(x, "Shadows").Dir == 1 && Of(x, "Crowd").Dir == 0, "processor limit with room: raise what the card pays");
        x = Go(Set((gfx, "Low")), new() { Ses("g", 600, "GPU", 97) }, "FPS");
        Is(!x.Todo.Any(), "goal FPS never raises");
        x = Go(now, new() { Ses("g", 95, "GPU", 97, 4000) });
        Is(Of(x, "Textures").Dir == -1 && Of(x, "Textures").Why.Contains("98%"), "video memory full");
        x = Go(Set((tex, "Low")), new() { Ses("g", 95, "GPU", 97, 1500) });
        Is(Of(x, "Textures").Dir == 1, "video memory free");
        x = Go(now, none);
        Is(!x.Measured && x.Basis.StartsWith("Estimate") && x.Verdict.Length > 0, "estimate");
        Is(Go(now, none, r: Pc with { Gpu = "NVIDIA GeForce RTX 5090", VramMB = 32768 }).Todo.All(t => t.Dir >= 1), "strong card: nothing lowered");
        Is(Go(now, none, r: Pc with { Gpu = "NVIDIA GeForce GT 1030", VramMB = 2048 }).Level == 2, "weak card says so");
        Is(Go(now, none, r: Pc with { Gpu = "Strange 9" }).Basis.Contains("not in the list"), "unknown card");
        Is(Go(null, none, g: new FoundGame { Name = "Z", Key = "z" }).Basis.Contains("not in the list"), "unknown game");
        Is(Go(null, none).Items.Count == 0, "no file, no settings");
        var old = now.Snapshot();
        old["Shadows"] = "Low";
        x = Go(now, new() { Ses("g", 150, "GPU", 97, set: old) });
        Is(!x.Measured && x.Verdict.StartsWith("You changed 1 setting."), "changed since: measure first " + x.Verdict);
        x = Go(now, new() { Ses("g", 150, "GPU", 97, set: old, day: 1), Ses("g", 70, "GPU", 97, set: now.Snapshot(), day: 2) });
        Is(x.Measured && x.Verdict.StartsWith("70") && x.Effects.Count == 1 && x.Effects[0].Contains("Shadows Low → Ultra") && x.Effects[0].Contains("150 → 70"), "effect of a change: " + string.Join(";", x.Effects));
        x = Go(now, new() { Ses("g", 150, "GPU", 97, day: 1), Ses("g", 150, "GPU", 97, set: old, day: 2) });
        Is(!x.Measured, "records from before a change do not count");
        Is(Go(now, new() { Ses("other", 10, "GPU", 97) }).Measured == false, "other games do not count");
        Is(Go(now, new() { Ses("G", 60, "GPU", 97) }).Measured, "exe in any case");
        var other = Ses("g", 60, "GPU", 97);
        other.Gpu = "Old card";
        Is(!Go(now, new() { other }).Measured, "sessions on the old card do not count");
        Is(GameAdvisor.TargetFor("FPS", 200) == 200 && GameAdvisor.TargetFor("FPS", 360) == 240 && GameAdvisor.TargetFor("FPS", 0) == 60 && GameAdvisor.TargetFor("Looks", 144) == 60 && GameAdvisor.TargetFor("Balanced", 60) == 60 && GameAdvisor.TargetFor("Balanced", 75) == 60 && GameAdvisor.TargetFor("Balanced", 144) == 90, "targets");
        Is(GameAdvisor.GoalFor("Automatic", new() { Goal = "fps" }) == "FPS" && GameAdvisor.GoalFor("Looks", new() { Goal = "fps" }) == "Looks" && GameAdvisor.GoalFor("junk", null) == "Balanced", "goals");
        Is(GameAdvisor.Gigabytes("512 MB RAM") == .5f && GameAdvisor.Gigabytes("16 GB RAM") == 16 && GameAdvisor.Gigabytes("lots") == 0, "memory text");
        x = Go(Set((D("RT", "False=Off;True=On", 3, role: "rt"), "True")), none);
        Is(Of(x, "RT").Want == "Off" && Of(x, "RT").Why.Contains("no hardware"), "ray tracing on a card without it");
        x = Go(Set((D("Up", "DLSS;FSR2=FSR 2;FSR3=FSR 3;Off", 3, role: "upscaler"), "Off")), new() { Ses("g", 50, "GPU", 97) });
        Is(Of(x, "Up").Want == "FSR 3", "upscaler for AMD");
        x = Go(Set((D("Up", "DLSS;FSR2=FSR 2;FSR3=FSR 3;Off", 3, role: "upscaler"), "Off")), new() { Ses("g", 50, "GPU", 97) }, r: Pc with { Gpu = "NVIDIA GeForce RTX 2060" });
        Is(Of(x, "Up").Want == "DLSS", "upscaler for RTX");
        Is(Of(Go(Set((D("M", "A;B;C", 2, most: 1), "B")), new() { Ses("g", 400, "GPU", 97) }), "M").Dir == 0, "stops at the highest step worth it");
        // ---- anything goes in, sense comes out
        var rnd = new Random(11);
        string[] cards =
        {
            "",
            "Radeon RX 570 Series",
            "NVIDIA GeForce RTX 4090",
            "Intel(R) UHD Graphics 630",
            "NVIDIA GeForce GTX 750 Ti",
            "AMD Radeon RX 6600M"
        };
        string[] limits =
        {
            "",
            "GPU",
            "CPU",
            "Cap"
        };
        int runs = 0;
        foreach (var g in list.Games)
            for (int k = 0; k < 12; k++)
            {
                var f = new FoundGame
                {
                    Name = g.Name,
                    Key = g.Exe.FirstOrDefault() ?? "x",
                    Info = g
                };
                var p = f.Profile;
                GameSettings? s = null;
                if (p != null && k % 4 != 0)
                    s = Set(p.Settings.Select(d => (d, d.Steps.Length > 0 && rnd.Next(9) > 0 ? d.Steps[rnd.Next(d.Steps.Length)].raw : rnd.Next(3000).ToString())).ToArray());
                var h = Enumerable.Range(0, k % 3).Select(i =>
                {
                    var r = Ses(f.Key, rnd.Next(400), limits[rnd.Next(4)], rnd.Next(101), rnd.Next(9000), rnd.Next(2) == 0 ? s?.Snapshot() : null, 1 + i);
                    r.Game = g.Name;
                    return r;
                }).ToList();
                var rig = new Rig(cards[rnd.Next(cards.Length)], rnd.Next(3) * 4096, "", rnd.Next(64), new[] { 0, 60, 144, 360 }[rnd.Next(4)], 1920, 1080);
                string goal = GameAdvisor.Goals[rnd.Next(4)];
                var r2 = GameAdvisor.For(f, s, rig, h, goal);
                runs++;
                if (r2.Verdict.Length == 0 || r2.Basis.Length == 0 || r2.Target <= 0)
                    Is(false, "empty advice " + g.Name);
                foreach (var i in r2.Items)
                {
                    if ((i.Dir == 0) != (i.Now == i.Want))
                        Is(false, $"direction {g.Name} {i}");
                    if (i.Dir != 0 && i.Why.Length == 0)
                        Is(false, $"no reason {g.Name} {i}");
                    if (i.Name.Length == 0 || i.Want.Length == 0 && i.Now.Length > 0)
                        Is(false, "blank " + g.Name + i);
                }

                if (GameAdvisor.Text(r2).Length < 10)
                    Is(false, "text");
            }

        Is(runs > 1000, "ran " + runs);
        // ---- changes noted by themselves
        var one = new Dictionary<string, string>
        {
            ["setting.shaderquality"] = "1",
            ["setting.mat_vsync"] = "0"
        };
        var two = new Dictionary<string, string>(one)
        {
            ["setting.shaderquality"] = "0"
        };
        var found = Changes.FoundIn(new() { Ses("cs2", 100, "GPU", 97, set: one, day: 1), Ses("cs2", 100, "GPU", 97, set: one, day: 2), Ses("cs2", 140, "GPU", 97, set: two, day: 3), Ses("cs2", 140, "GPU", 97, day: 4) });
        Is(found.Count == 1 && found[0].Text == "Shader detail High → Low" && found[0].Exe == "cs2" && found[0].Found && found[0].At.Day == 3, "settings change found: " + string.Join(";", found.Select(f => f.Text)));
        Is(Changes.FoundIn(new() { Ses("zzz", 1, "GPU", 1, set: new() { ["q"] = "1" }, day: 1), Ses("zzz", 1, "GPU", 1, set: new() { ["q"] = "2" }, day: 2) }).Count == 0, "unknown keys are left out");
        // ---- records and config, old and new
        var back = JsonSerializer.Deserialize<SessionRecord>(JsonSerializer.Serialize(Ses("g", 1, "GPU", 1, set: one)))!;
        Is(back.Settings!["setting.shaderquality"] == "1", "settings are kept");
        Is(JsonSerializer.Deserialize<SessionRecord>("{\"Game\":\"x\"}")!.Settings == null && !JsonSerializer.Serialize(Ses("g", 1, "GPU", 1)).Contains("Settings"), "old records");
        var c = JsonSerializer.Deserialize<Config>("{\"GameGoals\":null,\"CockpitTheme\":\"nope\",\"Goal\":\"x\",\"CockpitScreen\":null}")!;
        c.Upgrade();
        Is(c.GameGoals != null && c.CockpitTheme == "Ice" && c.Goal == "Automatic" && c.CockpitScreen == "", "config repaired");
        c = JsonSerializer.Deserialize<Config>("{}")!;
        c.Upgrade();
        Is(!c.Cockpit && c.CockpitTheme == "", "off until asked for");
        // ---- how hard NotchHUD works
        Is(c.Speed == "Balanced" && (c.UpdateRate, c.SensorSec, c.AnimFps, c.MotionFps, c.CockpitFps, c.CockpitGameRate) == (4, 1, 60, 20, 60, 4), "Balanced to begin with, as NotchHUD always ran");
        c.UseSpeed("Light");
        Is(c.Speed == "Light" && c.UpdateRate == 2 && c.SensorSec == 2 && c.AnimFps == 30 && c.CockpitGameRate == 1 && c.SpeedOf() == "Light", "Light sets every number");
        c.MotionFps = 33;
        Is(c.SpeedOf() == "Custom", "one number of its own makes it Custom");
        c.UseSpeed("Custom");
        Is(c.MotionFps == 33 && c.UpdateRate == 2, "and Custom keeps the numbers");
        c = JsonSerializer.Deserialize<Config>("{\"UpdateRate\":3,\"SensorSec\":0,\"AnimFps\":500,\"CockpitFps\":1,\"CockpitGameRate\":9,\"Speed\":\"Turbo\"}")!;
        c.Upgrade();
        Is((c.UpdateRate, c.SensorSec, c.AnimFps, c.CockpitFps, c.CockpitGameRate) == (4, 1, 60, 10, 4) && c.Speed == "Custom", $"bad numbers repaired: {c.UpdateRate} {c.SensorSec} {c.AnimFps} {c.CockpitFps} {c.CockpitGameRate} {c.Speed}");
        c = JsonSerializer.Deserialize<Config>("{\"UpdateRate\":1,\"SensorSec\":5,\"AnimFps\":15,\"MotionFps\":5,\"CockpitFps\":10,\"CockpitGameRate\":1}")!;
        c.Upgrade();
        Is(c.Speed == "Custom" && c.UpdateRate == 1 && c.SensorSec == 5, "the slowest numbers are kept");
        c = JsonSerializer.Deserialize<Config>("{\"Speed\":\"Balanced\",\"CockpitFps\":30}")!;
        c.Upgrade();
        Is(c.CockpitFps == 60 && c.Speed == "Balanced" && c.LyricWord == "Inflate", $"Balanced from before gets the new lyrics rate: {c.CockpitFps} {c.Speed}");
        c = JsonSerializer.Deserialize<Config>("{\"Speed\":\"Custom\",\"CockpitFps\":30,\"LyricWord\":\"Grow\"}")!;
        c.Upgrade();
        Is(c.CockpitFps == 30 && c.LyricWord == "Grow", "a rate of one's own and the old word stay");
        // ---- the lyrics' clock: an even rate, not the 16 ms steps of a Windows Forms timer
        using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-30000, -30000), Size = new Size(10, 10) })
        {
            host.CreateControl();
            _ = host.Handle;
            int ticks = 0;
            using var pace = new Pacer(host, () => ticks++);
            pace.Start(60, 60);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 1000) { Application.DoEvents(); Thread.Sleep(1); }
            pace.Stop();
            Is(ticks is >= 54 and <= 62, $"60 a second asked, {ticks} came in a second");
            ticks = 0;
            pace.Start(144, 60);
            sw.Restart();
            while (sw.ElapsedMilliseconds < 500) { Application.DoEvents(); Thread.Sleep(1); }
            pace.Stop();
            Is(ticks <= 32, $"and never more than the screen shows: {ticks} in half a second at 60 Hz");
        }
        // ---- the cover of what plays
        using (var pic = CockpitView.Picture(CockpitPreview.SampleCover(), 108)) Is(pic is { Width: 108, Height: 108 }, "a cover is read and made small");
        Is(CockpitView.Picture(new byte[] { 1, 2, 3, 4 }, 108) == null && CockpitView.Picture(null, 108) == null, "and bytes that are no picture are none");
        using (var wide = new Bitmap(640, 360))
        {
            using var ms = new MemoryStream();
            wide.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            using var pic = CockpitView.Picture(ms.ToArray(), 108);
            Is(pic is { Width: 108, Height: 60 }, "a video's picture keeps its shape");
        }
        using (var cv = new CockpitView())
        {
            var cd = CockpitPreview.Social(CockpitPreview.Sample(true));
            cv.Setup(new Size(1920, 1080), "Glass", true, null, cd.Extra);
            using var pic = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            cv.Draw(pic, cd, true, true, 0);
            Is(cv.Draw(pic, cd, false, false, 0, "media").Count == 0, "the music card rests with the same cover");
            cd.Cover = CockpitPreview.SampleCover();
            Is(cv.Draw(pic, cd, false, false, 0, "media").Count == 1, "and is drawn again with a new one");
            cd.Cover = null;
            Is(cv.Draw(pic, cd, false, false, 0, "media").Count == 1, "or with none, which shows a note");
        }
        // ---- apps
        var known = GameList.Current;
        Is(known.Apps.Count >= 30 && known.Apps.All(a => a.Show.Count > 0 && Apps.KindName(a.Kind) != "App"), $"the shipped list knows {known.Apps.Count} apps, each of a known kind");
        Is(known.AppOf("blender")?.Name == "Blender" && known.AppOf("OBS64")?.Name == "OBS Studio" && known.AppOf("Godot_v4.3-stable_win64")?.Name == "Godot" && known.AppOf("chrome")?.Kind == "browser", "apps by their process, and Godot by how its name starts");
        Is(known.AppOf("notepad") == null && known.AppOf("") == null && known.AppOf("blenderx") == null && known.Games.All(g => g.Exe.All(e => known.AppOf(e) == null)), "no game and no other program is taken for an app");
        var olderList = GameList.Parse("{\"updated\":\"2026-01-01\",\"power\":[{\"match\":\"x\",\"power\":1}],\"profiles\":{},\"games\":[{\"name\":\"g\",\"exe\":[]}]}");
        Is(olderList is { Apps.Count: 0 }, "a list from before apps still reads");
        var badApps = GameList.Parse("{\"updated\":\"2026-01-01\",\"power\":[{\"match\":\"x\",\"power\":1}],\"profiles\":{},\"games\":[{\"name\":\"g\",\"exe\":[]}],\"apps\":[{\"name\":\"All\",\"exe\":[\"*\"]},{\"name\":\"\",\"exe\":[\"a\"]},{\"name\":\"Ok\",\"exe\":[\"ok\"],\"tips\":[null,\"t\"]}]}");
        Is(badApps is { Apps.Count: 1 } && badApps.Apps[0].Tips.Count == 1 && badApps.AppOf("anything") == null, "an app that would match every program, or has no name, is dropped");
        Is(Apps.Listed(known.AppOf("chrome")!, new[] { "Google Chrome" }) && Apps.Listed(known.AppOf("blender")!, new[] { "Blender 4.2" }) && !Apps.Listed(known.AppOf("blender")!, new[] { "Blenderwerk" }), "installed apps found by the name Windows lists them under");
        string ini = "[General]\nName=Untitled\n[Output]\nMode=Simple\n[SimpleOutput]\nStreamEncoder=x264\n[AdvOut]\nEncoder=jim_nvenc\n";
        Is(Apps.Encoder(ini, "f") is { Name: "x264", Hardware: false }, "OBS in simple mode: x264 is the processor");
        Is(Apps.Encoder(ini.Replace("Mode=Simple", "Mode=Advanced"), "f") is { Name: "NVIDIA NVENC", Hardware: true }, "in advanced mode its own encoder counts");
        Is(Apps.Encoder("[Output]\nMode=Simple\n", "f") == null && Apps.Encoder(ini.Replace("x264", "something_new"), "f") is { Hardware: null }, "no encoder, or one not known, says nothing");
        string obsDir = Path.Combine(Path.GetTempPath(), "NotchHUD-tests", "obs-" + Environment.ProcessId); // the game suites run side by side
        Directory.CreateDirectory(Path.Combine(obsDir, "basic", "profiles", "Main"));
        File.WriteAllText(Path.Combine(obsDir, "user.ini"), "[Basic]\nProfile=Main\nProfileDir=Main\n");
        File.WriteAllText(Path.Combine(obsDir, "basic", "profiles", "Main", "basic.ini"), ini);
        Is(Apps.Obs(obsDir) is { Name: "x264" }, "the profile OBS uses is found and read");
        File.WriteAllText(Path.Combine(obsDir, "user.ini"), "[Basic]\nProfileDir=..\\..\\x\n");
        Is(Apps.Obs(obsDir) == null, "and a profile name that climbs out is not followed");
        try { Directory.Delete(obsDir, true); } catch { }
        var m = new Sensors();
        var blender = new AppWatch(known.AppOf("blender")!, "blender");
        (blender.Gpu, blender.Cpu, blender.Enc, blender.Dec, blender.VramMB) = (5, 85, 0, 0, 3000);
        for (int i = 0; i < 70; i++) blender.Second(0, m);
        var rec = blender.Record();
        Is(rec.Found.GetValueOrDefault("cpu") == 70 && rec.Seconds == 70 && rec.Cpu == 85 && rec.VramPeakMB == 3000 && blender.NowFound == "cpu", "Blender rendering on the processor is noticed");
        (blender.Gpu, blender.Cpu) = (95, 10);
        blender.Second(0, m);
        Is(blender.NowFound == "", "and the notch stops saying so once the graphics card works");
        var shortOne = new AppWatch(known.AppOf("blender")!, "blender");
        (shortOne.Gpu, shortOne.Cpu) = (5, 85);
        for (int i = 0; i < 30; i++) shortOne.Second(0, m);
        Is(shortOne.Record().Found.Count == 0, "half a minute of it is not a finding");
        var chrome = new AppWatch(known.AppOf("chrome")!, "chrome");
        (chrome.Gpu, chrome.Cpu, chrome.Dec) = (1, 40, 0);
        for (int i = 0; i < 61; i++) chrome.Second(30, m);
        Is(chrome.Record().Found.ContainsKey("accel") && chrome.Record().Fps == 30, "a browser playing video without the graphics card is noticed");
        foreach (string id in new[] { "cpu", "encode", "accel", "vram", "ram", "hot", "obs" })
        {
            var f = Apps.Explain(id, 600, known.AppOf("obs64"), new ObsEncoder("obs_x264", "x264", false, ""));
            Is(f.Chip.Length > 0 && f.Text.Length > 0 && (f.Tip.Length > 0), $"finding {id} says what and where to change it: {f.Text}");
        }
        Is(Apps.Findings(known.AppOf("obs64")!, new[] { rec }, new ObsEncoder("x", "x264", false, ""))[0].Id == "obs", "OBS set to x264 comes first");
        var appRows = new List<GamesForm.AppRow>
        {
            new(known.AppOf("blender")!, new() { rec }, null),
            new(known.AppOf("obs64")!, new(), new ObsEncoder("obs_x264", "x264", false, "basic.ini")),
        };
        using (var gf = new GamesForm(new Config(), Pc, ("", ""), () => { }, new(), null, appRows))
        {
            Is(gf.Listed == 3, "the Games window lists apps under their own heading");
            var (rows, facts, got) = gf.AppSheet(appRows[1]);
            Is(rows.Count == 1 && rows[0][0] == "Encoder" && rows[0][2] == "AMD HW" && got.Count == 1 && facts.Count >= 1, "OBS: its encoder, the one to use on this card, and where to change it");
            (rows, facts, got) = gf.AppSheet(appRows[0]);
            Is(rows.Any(r => r[0] == "Processor" && r[1] == "85% on average") && got[0].Id == "cpu", "Blender: what it took, and what was found");
        }
        Is(GamesForm.HardwareEncoder("AMD Radeon RX 7800 XT") == "AMD HW" && GamesForm.HardwareEncoder("Intel(R) Arc(TM) B580") == "QuickSync", "the encoder for each maker");
        Is(Hotkeys.Commands.Select(h => h.Default).Distinct().Count() == Hotkeys.Commands.Length, "no shortcut twice");
        // ---- the Cockpit in every theme and size
        var sizes = new[]
        {
            new Size(2560, 1440),
            new Size(1920, 1080),
            new Size(1366, 768),
            new Size(1280, 720),
            new Size(3440, 1440),
            new Size(1080, 1920),
            new Size(1024, 600),
            new Size(5120, 1440),
            new Size(3840, 2160),
            new Size(1024, 1280),
            new Size(480, 1920)
        };
        string lng = string.Concat(Enumerable.Repeat("Wörter ohne Ende 漢字 ", 30));
        var wild = CockpitPreview.Sample(true);
        wild.Game = lng;
        wild.Music = lng;
        wild.CpuName = lng;
        wild.GpuName = lng;
        wild.Fps = 12345;
        wild.Median = 0;
        wild.Insights = Enumerable.Range(0, 30).Select(i => (lng, i % 3)).ToList();
        wild.Events = Enumerable.Range(0, 400).Select(i => i % 2 == 0 ? lng : "").ToList();
        wild.Programs = Enumerable.Range(0, 40).Select(i => new Busy(lng, 1e6f, 1e9f)).ToList();
        wild.Parts = Enumerable.Range(0, 40).Select(i => (lng, lng, 2)).ToList();
        wild.Threads = Enumerable.Repeat(200f, 256).ToArray();
        wild.Advice!.Verdict = lng;
        wild.Advice.Basis = lng;
        wild.Alert = new Alert("x", lng, lng, Color.Red);
        wild.Advice.Items = Enumerable.Range(0, 60).Select(i => new SettingAdvice(lng, lng, lng + "x", i % 4 - 1, lng)).ToList();
        wild.Timeline = new()
        {
            float.NaN,
            5,
            float.PositiveInfinity
        };
        var nan = new CockpitData
        {
            Now = DateTime.Now,
            InGame = true,
            CpuLoads = Enumerable.Repeat(float.NaN, 50).ToList(),
            Pings = new()
            {
                float.NaN,
                float.NaN,
                float.NaN
            },
            Timeline = new()
            {
                0,
                0,
                0
            },
            Frames = new float[5],
            FrameCount = 5,
            Threads = new[]
            {
                float.NaN
            },
            Advice = new GameAdvice()
        };
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        int drawn = 0;
        // Every theme in every size takes long, and Windows draws one picture at a time in a program: "1/3" is the first of three programs.
        var share = a.Length > 1 ? a[1].Split('/').Select(int.Parse).ToArray() : new[] { 1, 1 };
        var themes = Theme.AccentNames.Where((_, i) => i % share[1] == share[0] - 1).ToArray();
        foreach (string theme in themes)
        {
            foreach (var size in sizes)
            {
                using var view = new CockpitView();
                foreach (var d in new[]
                {
                    CockpitPreview.Sample(true),
                    CockpitPreview.Sample(false),
                    new CockpitData(),
                    nan,
                    wild
                }

                )
                {
                    try
                    {
                        view.Setup(size, theme, d.InGame);
                        using var bmp = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        float t = view.T.Animated ? 3 : 0;
                        view.Draw(bmp, d, true, true, t);
                        var again = view.Draw(bmp, d, false, true, t);
                        if (again.Count > 0)
                            problems.Add($"{theme} {size}: draws again without a change");
                        Interlocked.Increment(ref drawn);
                        var boxes = view.Boxes();
                        for (int i = 0; i < boxes.Count; i++)
                        {
                            if (boxes[i].r.X < 0 || boxes[i].r.Y < 0 || boxes[i].r.Right > size.Width + 1 || boxes[i].r.Bottom > size.Height + 1 || boxes[i].r.Width < 40 || boxes[i].r.Height < 30)
                                problems.Add($"{theme} {size}: {boxes[i].id} {boxes[i].r}");
                            for (int j = 0; j < i; j++)
                            {
                                var o = RectangleF.Intersect(boxes[i].r, boxes[j].r);
                                if (o.Width > 1 && o.Height > 1)
                                    problems.Add($"{theme} {size}: {boxes[i].id} over {boxes[j].id}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        problems.Add($"{theme} {size}: {ex.GetType().Name} {ex.Message} {ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Cockpit"))?.Trim()}");
                    }
                }
            }
        }
        foreach (var p in problems.Distinct().Take(12))
            Console.WriteLine("  " + p);
        Is(problems.IsEmpty, $"cockpit pictures: {problems.Count} problems in {drawn}");
        Is(drawn == themes.Length * sizes.Length * 5 && Theme.AccentNames.Count() == 21, "all drawn " + drawn);
        // only what changed is drawn again
        using (var view = new CockpitView())
        {
            var d = CockpitPreview.Sample(true);
            view.Setup(new Size(1920, 1080), "Mint", true);
            using var bmp = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            view.Draw(bmp, d, true, true, 0);
            d.Ping = 99;
            Is(view.Draw(bmp, d, false, false, 0).Count == 0, "slow cards wait for the second");
            Is(view.Draw(bmp, d, false, true, 0).Count == 1, "one value, one card");
            d.Fps = 20;
            Is(view.Draw(bmp, d, false, false, 0).Count == 1, "frame rate at once");
            using var fresh = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var v2 = new CockpitView();
            v2.Setup(new Size(1920, 1080), "Mint", true);
            v2.Draw(fresh, d, true, true, 0);
            int diff = 0;
            for (int y = 0; y < 1080; y += 3)
                for (int xx = 0; xx < 1920; xx += 3)
                    if (bmp.GetPixel(xx, y) != fresh.GetPixel(xx, y))
                        diff++;
            Is(diff == 0, "piece by piece looks the same as at once: " + diff);
        }

        // the window itself, far off the screen
        {
            string clicked = "";
            IntPtr before = GetForegroundWindow();
            using var f = new CockpitForm(Screen.PrimaryScreen!, s => clicked = s);
            f.Bounds = new Rectangle(-9000, -9000, 1920, 1080);
            f.Show();
            f.Feed(CockpitPreview.Sample(true), "Cyberpunk", true, 20, true);
            f.Feed(CockpitPreview.Sample(false), "Aurora", true, 20, true);
            f.Feed(CockpitPreview.Sample(false), "Aurora", false, 20, false);
            Application.DoEvents();
            Is(GetForegroundWindow() != f.Handle, "does not take the focus");
            Is(SendMessage(f.Handle, 0x21, IntPtr.Zero, IntPtr.Zero) == (IntPtr)3, "a click does not take it either");
            int ex = GetWindowLong(f.Handle, -20);
            Is((ex & 0x08000000) != 0 && (ex & 0x8) == 0, "never activates, not on top");
            using var shot = new Bitmap(1920, 1080);
            f.DrawToBitmap(shot, new Rectangle(0, 0, 1920, 1080));
        }

        // arranging in the window: what Done keeps is what shows, and still shows after the next readings
        {
            var kept = new Dictionary<string, string>();
            var data = CockpitPreview.Social(CockpitPreview.Sample(false));
            int plans = 0;
            using var f = new CockpitForm(Screen.PrimaryScreen!, _ => { });
            f.Own = kind => kept.GetValueOrDefault(kind);
            // As the notch does it: keep, then feed at once.
            f.Keep = (kind, plan, one) => { NotchWindow.KeepPlan(kept, kind, kind, plan, one); plans++; f.Feed(data, "Glass", true, 20, true, $"{plans}|"); }; // no game runs: both keys are the same
            f.Bounds = new Rectangle(-9000, -9000, 1920, 1080);
            f.Show();
            f.Feed(data, "Glass", true, 20, true, "0|");
            Application.DoEvents();
            T Field<T>(object o, string name) => (T)o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;
            var view = Field<CockpitView>(f, "_view");
            f.Arrange();
            var ed = Field<CockpitEditor>(f, "_editor");
            using var b = new Bitmap(1920, 1080);
            using var g = Graphics.FromImage(b);
            ed.Draw(g);
            var r = view.Place(ed.Plan.Find("hero")!);
            ed.Down(new(r.Right, r.Y + r.Height / 2));
            ed.Move(new(r.Right + 120, r.Y + 40));
            ed.Up();
            ed.Draw(g);
            string want = ed.Plan.ToString();
            var done = Field<List<(RectangleF box, string action)>>(ed, "_spots").First(s => s.action == "save").box;
            ed.Down(new(done.X + done.Width / 2, done.Y + done.Height / 2));
            Application.DoEvents();
            Is(kept.GetValueOrDefault(view.Kind) == want, $"Done keeps the new arrangement: {kept.GetValueOrDefault(view.Kind) ?? "nothing"}");
            Is(!f.Editing, "and the editor is closed");
            for (int i = 0; i < 3; i++) { f.Feed(data, "Glass", true, 20, i == 0, $"{plans}|"); Application.DoEvents(); }
            Is(view.Plan.ToString() == want, $"and shows it: {view.Plan}");
            // Lyrics move on their own timer, which draws the music card alone; during a benchmark, as without one the main card has them.
            data.InGame = true;
            data.Benching = true;
            var sing = Field<Pacer>(f, "_sing");
            data.Lyrics = Lyrics.Parse("[00:00.00]A line long enough that it never fits into the music card, not even on a wide screen like this one\n[00:30.00]next");
            data.Track = data.Track with { Position = 1, At = DateTime.Now, Playing = true };
            f.Feed(data, "Glass", true, 20, true, $"{plans}|");
            Is(sing.Enabled, "lyrics that play move on their own");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var render = typeof(CockpitForm).GetMethod("Render", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            for (int i = 0; i < 60; i++)
            {
                data.Track = data.Track with { At = data.Track.At.AddMilliseconds(-33) }; // a picture's time further into the song
                render.Invoke(f, new object?[] { false, true, "media" });
            }
            double each = timer.Elapsed.TotalMilliseconds / 60;
            using (var pic = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                int redrawn = 0;
                for (int i = 0; i < 10; i++)
                {
                    data.Track = data.Track with { At = data.Track.At.AddMilliseconds(-33) };
                    view.Moment = DateTime.Now;
                    redrawn += view.Draw(pic, data, false, false, 0, "media").Count;
                }
                Is(redrawn == 10, $"a scrolling line is drawn again for every picture: {redrawn} of 10");
                data.Lyrics = Lyrics.Parse("[00:00.00]short\n[00:30.00]next");
                view.Draw(pic, data, false, false, 0, "media");
                int still = 0;
                for (int i = 0; i < 10; i++) { view.Moment = DateTime.Now; still += view.Draw(pic, data, false, false, 0, "media").Count; }
                Is(still == 0, $"and a short one that rests is not: {still}");
                data.Lyrics = Lyrics.Parse("[00:00.00]A line long enough that it never fits into the music card, not even on a wide screen like this one\n[00:30.00]next");
            }
            Console.WriteLine($"music card alone: {each:0.0} ms a picture");
            Is(each < 12, $"and that costs little: {each:0.0} ms");

            // Without a benchmark the main card sings them in place of the clock or the frame rate, and the music card leaves them out.
            data.Benching = false;
            Is(view.Sings(data), "in a game the main card keeps singing");
            data.Fps = 143.6f; data.Median = 6.9f;
            using (var pic = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                view.Moment = DateTime.Now;
                view.Draw(pic, data, true, true, 0);
                data.Fps = 98;
                view.Moment = DateTime.Now;
                Is(view.Draw(pic, data, false, false, 0, "hero").Count == 1, "and a new frame rate is drawn small above the words");
            }
            data.InGame = false;
            data.AppFps = 60;
            Is(view.Sings(data), "as with an app in front");
            data.AppFps = float.NaN;
            f.Feed(data, "Glass", true, 20, true, $"{plans}|");
            Is(view.Sings(data) && sing.Enabled, "without a game the main card sings");
            data.Track = data.Track with { Position = 40, At = DateTime.Now };
            Is(!view.Sings(data), "and gives the clock back a little after the last line");
            data.Lyrics = Lyrics.Parse("[00:00.00]Welcome to the party where everybody dies at the end\n[00:30.00]next");
            data.Track = data.Track with { Position = 1, At = DateTime.Now };
            f.Feed(data, "Glass", true, 20, true, $"{plans}|");
            timer.Restart();
            for (int i = 0; i < 60; i++)
            {
                data.Track = data.Track with { At = data.Track.At.AddMilliseconds(-33) };
                render.Invoke(f, new object?[] { false, true, "hero" });
            }
            double big = timer.Elapsed.TotalMilliseconds / 60;
            using (var pic = new Bitmap(1920, 1080, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                view.Moment = DateTime.Now;
                view.Draw(pic, data, true, true, 0);
                int words = 0, music = 0;
                for (int i = 0; i < 10; i++)
                {
                    data.Track = data.Track with { At = data.Track.At.AddMilliseconds(-33) };
                    view.Moment = DateTime.Now;
                    words += view.Draw(pic, data, false, false, 0, "hero").Count;
                    music += view.Draw(pic, data, false, false, 0, "media").Count;
                }
                Is(words == 10, $"the word sung now moves for every picture: {words} of 10");
                Is(music <= 1, $"while the music card, without lyrics now, rests (once at most, for its clock): {music}");
                data.Track = data.Track with { Position = 20, At = DateTime.Now };
                view.Draw(pic, data, false, false, 0, "hero");
                int rests = 0;
                for (int i = 0; i < 10; i++) { view.Moment = DateTime.Now; rests += view.Draw(pic, data, false, false, 0, "hero").Count; }
                Is(rests == 0, $"a line all sung rests: {rests}");
            }
            Console.WriteLine($"main card singing: {big:0.0} ms a picture");
            Is(big < 16, $"and that costs little too: {big:0.0} ms");
            data.Track = data.Track with { Playing = false };
            Is(!view.Sings(data), "a pause gives the clock back");
            data.Track = data.Track with { Playing = true };
            data.InGame = true;
            data.Benching = true;
            Is(!view.Sings(data), "and a benchmark its big numbers");
            data.Benching = false;
            data.Lyrics = Lyrics.Parse("[00:00.00]A line long enough that it never fits into the music card, not even on a wide screen like this one\n[00:30.00]next");
            data.Track = data.Track with { Position = 1, At = DateTime.Now };
            f.Feed(data, "Glass", true, 20, true, $"{plans}|");
            f.Feed(data, "Glass", false, 20, true, $"{plans}|");
            Is(!sing.Enabled, "not with motion switched off");
            data.Track = data.Track with { Playing = false };
            f.Feed(data, "Glass", true, 20, true, $"{plans}|");
            Is(!sing.Enabled, "nor while the song is paused");

            // With a game: for this game only, then for everything again.
            var both = new Dictionary<string, string> { ["wide"] = "a" };
            NotchWindow.KeepPlan(both, "wide", "wide|g", "b", true);
            Is(both.Count == 2 && both["wide"] == "a" && both["wide|g"] == "b", "only for the game keeps the other one");
            NotchWindow.KeepPlan(both, "wide", "wide|g", "c", false);
            Is(both.Count == 1 && both["wide"] == "c", "for everything takes the game's own away");
            NotchWindow.KeepPlan(both, "wide", "wide", "", false);
            Is(both.Count == 0, "reset goes back to the standard one");
        }

        // the games window
        {
            var cfg = new Config();
            int told = 0;
            using var f = new GamesForm(cfg, Pc, ("g", ""), () => told++, new() { (game, now), (new FoundGame { Name = "Unknown", Key = "u" }, null) }, new() { Ses("g", 60, "GPU", 97) });
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-9000, -9000);
            f.Show();
            Application.DoEvents();
            Is(f.Listed == 2, "games listed");
            var box = All(f).OfType<ComboBox>().First();
            box.SelectedIndex = 1;
            Is(cfg.GameGoals["g"] == "Looks" && told == 1, "goal kept for the game");
            box.SelectedIndex = 0;
            Is(cfg.GameGoals.Count == 0, "back to the usual goal");
            f.Size = new Size(900, 520);
            Application.DoEvents();
        }

        {
            using var f = new GamesForm(new Config(), Pc, ("", ""), () =>
            {
            }, new(), new());
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-9000, -9000);
            f.Show();
            Is(f.Listed == 0, "no games at all");
        }

        Is(Guide.Find("own-cockpit") != null && Guide.Find("pre-settings") != null, "guide entries");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    static IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => All(x).Prepend(x));
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr h, int i);
}
