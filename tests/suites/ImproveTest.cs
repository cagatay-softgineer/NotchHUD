using System.Reflection;
using System.Text.Json.Nodes;

namespace NotchHUD;
sealed class ImproveHost : ISettingsHost
{
    public Config Config { get; init; } = new();

    public Func<string, JsonObject> M = _ => new();
    public JsonObject ImproveMessage(string id) => M(id);
    public void OpenGames()
    {
    }

    public void ArrangeCockpit()
    {
    }

    public string LinkState(string w) => "";
    public string PhoneAddress => "";
    public string PhoneTrouble => "";
    public string ProfileInUse => "Default";
    public bool ProfileByGame => false;
    public (string Key, string Name)? CurrentGame => null;

    public void Changed()
    {
    }

    public void ShowLayoutChange()
    {
    }

    public void UseProfile(string n, bool b = false, bool a = false)
    {
    }

    public void AddProfile(Profile p, bool u)
    {
    }

    public string UniqueProfileName(string n) => n;
    public bool RenameProfile(string a, string b) => true;
    public bool DeleteProfile(string n) => true;
    public void SetGameProfile(string k, string g, string? p)
    {
    }

    public void PauseHotkeys()
    {
    }

    public HashSet<string> ApplyHotkeys() => new();
    public bool HotkeyTaken(string id) => false;
    public void ShowProblems(string id = "")
    {
    }

    public void ToggleCockpit()
    {
    }
}

static class ImproveTestMain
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

    const BindingFlags B = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static void Wait(int ms)
    {
        long e = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < e)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    static T Do<T>(Task<T> t)
    {
        while (!t.IsCompleted)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }

        return t.Result;
    }

    static IEnumerable<Control> Tree(Control c)
    {
        foreach (Control x in c.Controls)
        {
            yield return x;
            foreach (var y in Tree(x))
                yield return y;
        }
    }

    static int Rows(string db)
    {
        var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("python", $"\"{Srv}\" --insights --data \"{db}\"") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        Last = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return JsonNode.Parse(Last)!["pcs"]!.GetValue<int>();
    }

    static string Srv = "", Last = "";
    [STAThread]
    /// <summary>The choices made in the installer: taken over once, only the known ones, and the file is gone after.</summary>
    static void Setup()
    {
        string path = Path.Combine(Log.Folder, "setup-test.json");
        File.WriteAllText(path, "{\"Accent\":\"Synthwave\",\"Position\":\"Left\",\"Language\":\"de\",\"Optimizer\":false,\"Record\":false,\"Learn\":true,"
            + "\"Apps\":false,\"HealthWatch\":false,\"EventWatch\":true,\"NetWatch\":false,\"WeekReport\":false,\"CheckUpdates\":false,\"Lyrics\":true,"
            + "\"Improve\":true,\"ImproveNames\":true,\"ShareId\":\"planted\",\"Monitor\":\"x\"}");
        var c = new Config();
        Is(c.FromSetup(path), "setup: the installer's choices are read");
        Is((c.Accent, c.Position, c.Language) == ("Synthwave", "Left", "de"), "setup: theme, position and language");
        Is(!c.Optimizer && !c.Record && c.Learn && !c.Apps && !c.HealthWatch && c.EventWatch && !c.NetWatch && !c.WeekReport && !c.CheckUpdates && c.Lyrics, "setup: every tick");
        Is(c.Improve && c.ImproveNames && c.ImproveAsked, "setup: yes to Help improve, and it is not asked again");
        Is(c.ShareId == "" && c.Monitor == "", "setup: settings the installer does not ask about are left alone");
        Is(!File.Exists(path), "setup: the file is deleted");
        Is(!c.FromSetup(path), "setup: nothing the second time");

        File.WriteAllText(path, "{\"Improve\":false,\"ImproveNames\":true,\"Accent\":\"NoSuchTheme\",\"Position\":\"Top\",\"Language\":\"xx\"}");
        c = new Config();
        Is(c.FromSetup(path), "setup: an update's answer is read");
        Is(!c.Improve && !c.ImproveNames && c.ImproveAsked, "setup: no to Help improve names nothing, and it is not asked again");
        Is((c.Accent, c.Position, c.Language) == ("Ice", "Center", ""), "setup: unknown theme, position and language are left out");
        Is(c.Optimizer && c.CheckUpdates, "setup: ticks not in the file keep their defaults");

        File.WriteAllText(path, "not json");
        c = new Config();
        Is(!c.FromSetup(path) && !File.Exists(path) && !c.ImproveAsked, "setup: a damaged file changes nothing and is deleted");
    }

    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        WindowsFormsSynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        if (!Log.Folder.Contains("NotchHUD-tests"))
            return 9;
        Srv = a[0];
        string db = a[1], outDir = a[2];
        Setup();
        File.Copy(Path.Combine(TestRunner.Data, "history.json"), Path.Combine(Log.Folder, "history.json"), true);
        int port = 8791;
        if (File.Exists(db))
            File.Delete(db);
        var server = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("python", $"\"{Srv}\" --host 127.0.0.1 --port {port} --data \"{db}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        server.StandardOutput.ReadLine();
        try
        {
            var c = new Config
            {
                CommunityUrl = $"http://127.0.0.1:{port}"};
            foreach (var r in History.All())
                (r.Cpu, r.Gpu) = ("AMD Ryzen 7 9800X3D", "NVIDIA GeForce RTX 4070");
            var real = History.Snapshot();
            Is(real.Count > 50, "history " + real.Count);
            string cpu = real[^1].Cpu, gpu = real[^1].Gpu;
            JsonObject Mine(string id) => Improve.Message(id, new Part(cpu, null, 95, "from the processor"), new Part(gpu, null, 90, "maker's specification"), 31.2f, 4039, new() { "gpu power" }, "31.0.21925.1001", new BenchResult { Cpu = cpu, Gpu = gpu, Single = 900, Multi = 900, Memory = 900, Graphics = 900, Drive = 900, Total = 900 }, History.Snapshot());
            Is(!c.Improve && !c.ImproveAsked, "off to begin with");
            Is(!Improve.Due(c, DateTime.Now), "not due");
            Is(Do(Improve.Send(c, Mine)) == "" && Rows(db) == 0 && c.ImproveId == "", "nothing leaves before a yes");
            c.Improve = true;
            Is(Improve.Due(c, DateTime.Now), "due after a yes");
            string t = Do(Improve.Send(c, Mine));
            Is(t == "", "taken: " + t);
            Is(Rows(db) == 1, "one report");
            Is(c.ImproveId.Length == 40 && c.ShareId == "", "a number of its own");
            Is(!Improve.Due(c, DateTime.Now) && !Improve.Due(c, DateTime.Now.AddHours(23)) && Improve.Due(c, DateTime.Now.AddHours(25)), "once a day");
            Is(Improve.Due(c, DateTime.Now.AddDays(-3)), "clock set back");
            var m = Mine("x");
            File.WriteAllText(Path.Combine(outDir, "mine.json"), m.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            Is((int)m["cpulimit"]! == 95 && (int)m["gpulimit"]! == 0, "only limits of the part itself");
            int size = m.ToJsonString().Length;
            Is(size < 40000, "size " + size);
            var sent = c.ImproveSent;
            Is(Do(Improve.Send(c, Mine)) == "" && c.ImproveSent == sent, "the same again is not sent");
            c.ImproveSent = DateTime.Now.AddDays(-31);
            Is(Do(Improve.Send(c, Mine)) == "" && (DateTime.Now - c.ImproveSent).TotalMinutes < 1, "a sign of life each month");
            Is(Rows(db) == 1, "still one report");
            // hostile and broken history
            SessionRecord R(string exe, Action<SessionRecord>? f = null)
            {
                var r = new SessionRecord
                {
                    Exe = exe,
                    Game = "SecretGame of John",
                    Start = DateTime.Now,
                    Seconds = 1800,
                    Avg = 100,
                    Low1 = 60,
                    Low01 = 40,
                    Stutters = 30,
                    Limit = "GPU",
                    Cpu = "C",
                    Gpu = "G",
                    AvgGpuLoad = 95,
                    MaxCpuTemp = 80,
                    MaxGpuTemp = 70,
                    PeakVramMB = 4000,
                    MaxCpuClockMHz = 5000
                };
                f?.Invoke(r);
                return r;
            }

            JsonObject Of(params SessionRecord[] rs) => Improve.Message(new string ('a', 40), new Part("AMD Ryzen 7 9800X3D", null, 0, ""), new Part("Radeon RX 570 Series", null, 0, ""), 32, 4096, new(), "C:\\Users\\John", null, rs.Select(r =>
            {
                if (r.Cpu == "C")
                    r.Cpu = "AMD Ryzen 7 9800X3D";
                if (r.Gpu == "G")
                    r.Gpu = "Radeon RX 570 Series";
                return r;
            }).ToList());
            string cs2 = GameList.Current.Games.First(g => g.Name == "Counter-Strike 2").Exe[0];
            var nasty = Of(R(cs2, r =>
            {
                r.StutterCause = "SecretApp being busy";
                r.ThrottleWhat = "Secret";
                r.Limit = "Secret";
                r.AvgGpuLoad = float.NaN;
                r.PeakVramMB = float.PositiveInfinity;
                r.Low1 = 99999;
                r.Busy = new()
                {
                    ["SecretApp"] = 50
                };
                r.Note = "Secret";
                r.Build = "Secret";
                r.Events = new()
                {
                    "Secret"
                };
                r.Forecasts = new()
                {
                    ["SecretApp.exe"] = new[]
                    {
                        1,
                        1
                    },
                    ["vramsoon"] = new[]
                    {
                        3,
                        1
                    },
                    ["heatsoon"] = null !
                };
            }), R("SecretGame"), R("java:Secret"));
            string text = nasty.ToJsonString();
            Is(!text.Contains("Secret") && !text.Contains("John"), "nothing personal: " + text);
            Is(nasty["games"]!.AsArray().Count == 1 && (string)nasty["games"]![0]!["cause"]! == "background apps", "the kind of cause only");
            Is(nasty["alerts"]!.ToJsonString() == "{\"vramsoon\":[3,1]}", "forecasts " + nasty["alerts"]);
            Is(Do(Community.Send(c.CommunityUrl, nasty, "/v1/reports")) == "", "the server takes it");
            Is(Rows(db) == 2, "two PCs");
            foreach (var f in typeof(Detective).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string)))
            {
                string w = (string)f.GetRawConstantValue()!;
                Is(Detective.Plain(w) == w, "cause " + w);
                Is(Do(Community.Send(c.CommunityUrl, Of(R(cs2, r => r.StutterCause = w)), "/v1/reports")) == "", "server knows " + w);
                if (f.Name == "Drivers")
                    Wait(10);
            }

            Is(!Of(R(cs2, r => r.Gpu = "Other card")).ContainsKey("games"), "sessions on other parts");
            Is(!Of(R(cs2, r => r.Seconds = 200)).ContainsKey("games"), "short sessions");
            Is(!Of(R(cs2, r => r.Kind = "benchmark")).ContainsKey("games"), "runs of the benchmark");
            // games and apps NotchHUD does not know: only with the second yes, and only what a store or a publisher named
            JsonObject Named(bool names, Func<string, Origin?> look, params SessionRecord[] rs) => Improve.Message(new string ('a', 40), new Part("AMD Ryzen 7 9800X3D", null, 0, ""), new Part("Radeon RX 570 Series", null, 0, ""), 32, 4096, new(), "", null, rs.Select(r =>
            {
                (r.Cpu, r.Gpu) = ("AMD Ryzen 7 9800X3D", "Radeon RX 570 Series");
                return r;
            }).ToList(), names, look);
            var sky = new Origin("steam", 123456, "Sky Tower Tactics", "");
            var resolve = new Origin("signed", 0, "DaVinci Resolve", "Blackmagic Design Pty. Ltd.");
            Origin? Look(string exe) => exe == "Resolve" ? resolve : exe == "java:Secret" ? sky : null;
            Is(!Named(false, Look, R("SkyTower", r => r.Origin = sky), R("Resolve")).ContainsKey("new"), "nothing without the second yes");
            var named = Named(true, Look, R("SkyTower", r => r.Origin = sky), R("SkyTower", r => r.Origin = sky), R("Resolve"), R("MyThesis"), R("java:Secret"), R("Unsigned", r => r.Origin = new("signed", 0, "Thing", "")), R(cs2, r => r.Origin = sky));
            var fresh = named["new"]!.AsArray();
            Is(fresh.Count == 2, "only store games and signed apps: " + fresh.ToJsonString());
            Is((string)fresh[0]!["kind"]! == "game" && (int)fresh[0]!["steam"]! == 123456 && (string)fresh[0]!["name"]! == "Sky Tower Tactics" && (int)fresh[0]!["sessions"]! == 2 && (double)fresh[0]!["hours"]! == 1 && !((JsonObject)fresh[0]!).ContainsKey("by"), "a Steam game " + fresh[0]!.ToJsonString());
            Is((string)fresh[1]!["kind"]! == "app" && (string)fresh[1]!["by"]! == "Blackmagic Design Pty. Ltd." && (string)fresh[1]!["exe"]! == "Resolve" && !((JsonObject)fresh[1]!).ContainsKey("steam"), "a signed app " + fresh[1]!.ToJsonString());
            Is(!named.ToJsonString().Contains("Secret") && !named.ToJsonString().Contains("MyThesis") && !named.ToJsonString().Contains("John"), "nothing else: " + named.ToJsonString());
            Is(named["games"]!.AsArray().Count == 1, "a known game stays where it was");
            Is(Do(Community.Send(c.CommunityUrl, named, "/v1/reports")) == "", "the server takes them");
            var own = Origins.Signed(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
            Is(own is null || own.By.Contains("Microsoft"), "Windows' own files are Microsoft's, when signed in the file: " + own);
            string chrome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe");
            if (File.Exists(chrome))
                Is(Origins.Signed(chrome) is { Store: "signed", By: "Google LLC", Name: "Google Chrome" }, "a signed app: " + Origins.Signed(chrome));
            string bare = Path.Combine(Path.GetTempPath(), "notchhud-unsigned-test.exe");
            File.Copy(Environment.SystemDirectory + "\\..\\System32\\notepad.exe", bare, true);
            Is(Origins.Signed(bare) is null || Origins.Signed(bare)!.By.Contains("Microsoft"), "a copy keeps only its own signature");
            File.WriteAllBytes(bare, new byte[] { 0x4D, 0x5A, 0, 0 });
            Is(Origins.Signed(bare) is null, "an unsigned file has no publisher");
            File.Delete(bare);
            // settings and size
            var info = GameList.Current.ByExe(cs2)!;
            var prof = GameList.Current.Profiles[info.Profile];
            Dictionary<string, string> At(bool top) => prof.Settings.Where(d => d.Steps.Length > 1).ToDictionary(d => d.Key, d => top ? d.Steps[^1].raw : d.Steps[0].raw);
            var hi = Improve.Setup(R(cs2, r =>
            {
                r.Settings = At(true);
                (r.Width, r.Height) = (2560, 1440);
            }), info);
            var lo = Improve.Setup(R(cs2, r => r.Settings = At(false)), info);
            Is(hi == (2560, 1440, 100), "all high " + hi);
            Is(lo.quality == 0, "all low " + lo);
            Is(Improve.Setup(R(cs2), info) == (0, 0, -1), "not known");
            var mix = Of(R(cs2, r =>
            {
                r.Settings = At(true);
                r.Avg = 50;
                r.Start = DateTime.Now.AddDays(-2);
            }), R(cs2, r =>
            {
                r.Settings = At(false);
                r.Avg = 200;
            }), R(cs2, r =>
            {
                r.Settings = At(false);
                r.Avg = 100;
                r.Seconds = 5400;
            }));
            var g0 = mix["games"]![0]!;
            Is((double)g0["fps"]! == 125 && (int)g0["sessions"]! == 2, "only sessions with today's settings, by time: " + g0.ToJsonString());
            // unreachable, refused, deletion
            var far = new Config
            {
                CommunityUrl = "http://127.0.0.1:9",
                Improve = true
            };
            string why = Do(Improve.Send(far, Mine));
            Is(why == Community.Unreachable && far.ImproveSent == default && far.ImproveId.Length > 0, "no server: " + why);
            Is(Do(Improve.Delete(far)) == Community.Unreachable && far.ImproveId.Length > 0 && !far.Improve, "deletion can be tried again");
            // Send asks for the message first; deletion comes at the same moment
            c.ImproveMark = "";
            var sending = Improve.Send(c, id =>
            {
                Thread.Sleep(300);
                return Mine(id);
            });
            Wait(50);
            var deleting = Improve.Delete(c);
            Do(sending);
            Is(Do(deleting) == "", "deleted");
            Is(Rows(db) == 1, "nothing arrives after the deletion");
            Is(!c.Improve && c.ImproveId == "" && c.ImproveSent == default, "off and forgotten");
            Is(!Improve.Due(c, DateTime.Now), "stays off");
            Is(!Last.Contains("Secret"), "insights hold nothing personal");
            Improve.Quiet();
            // windows
            foreach (string lang in new[]
            {
                "en",
                "tr",
                "de",
                "es"
            }

            )
            {
                L.Use(lang);
                var k = new Config();
                ImproveForm New()
                {
                    var f = new ImproveForm(k, Mine)
                    {
                        StartPosition = FormStartPosition.Manual,
                        Location = new Point(-6000, -6000),
                        ShowInTaskbar = false
                    };
                    f.Show();
                    Wait(80);
                    return f;
                }

                void Fits(Control top, string where)
                {
                    foreach (var x in Tree(top).Where(x => x is Label or Button or CheckBox && x.Text.Length > 0))
                    {
                        int w = x is CheckBox tick ? tick.TextWidth : x.Width - (x is Button ? 6 : 0);
                        var need = TextRenderer.MeasureText(x.Text, x.Font, new Size(w, 9999), x is Button ? TextFormatFlags.Default : TextFormatFlags.WordBreak);
                        Is(need.Height <= x.Height + 2 && need.Width <= w + 2, $"{lang} {where} {need.Width}×{need.Height} in {w}×{x.Height}: {x.Text}");
                    }
                }

                void Shot(Form f, string n)
                {
                    using var b = new Bitmap(f.Width, f.Height);
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                    b.Save(Path.Combine(outDir, n + "-" + lang + ".png"));
                }

                var q = New();
                Fits(q, "question");
                Shot(q, "ask");
                if (lang != "en")
                    foreach (var l in Tree(q).OfType<Label>())
                        Is(!System.Text.RegularExpressions.Regex.IsMatch(l.Text, "^(May|Sent,|Never|What|You)"), lang + " translated " + l.Text);
                Is(!Form.ActiveForm?.Equals(q) ?? true, "does not take the keys");
                q.Later();
                Is(!k.ImproveAsked && !k.Improve, "later is no answer");
                q = New();
                q.Close();
                Is(k.ImproveAsked, "asked, " + lang);
                Is(!k.Improve, "closing means no");
                k = new Config();
                q = New();
                Tree(q).OfType<Button>().First().PerformClick();
                Is(k.Improve && k.ImproveAsked && q.IsDisposed, "yes");
                k = new Config();
                q = New();
                Tree(q).OfType<Button>().ElementAt(1).PerformClick();
                Is(!k.Improve && k.ImproveAsked, "no");
                k.ImproveSent = new DateTime(2026, 12, 27);
                using var sf = new SettingsForm(new ImproveHost { Config = k, M = Mine })
                {
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-6000, -6000),
                    ShowInTaskbar = false
                };
                sf.Show();
                sf.Height = 1500;
                sf.Open("Privacy and data");
                Wait(80);
                Fits(sf, "settings");
                Shot(sf, "settings");
                var box = Tree(sf).OfType<CheckBox>().ElementAt(0);
                Is(!box.Checked, "unticked: " + box.Text);
                k.ImproveAsked = false;
                box.Checked = true;
                Is(k.Improve && k.ImproveAsked, "ticked: on and never asked");
                sf.Close();
            }

            L.Use("en");
            // the real window
            var T = typeof(NotchWindow);
            var win = (NotchWindow)T.GetConstructor(B, new[] { typeof(bool) })!.Invoke(new object[] { true });
            _ = win.Handle;
            object? G(string n) => T.GetField(n, B)!.GetValue(win);
            void Set(string n, object? v) => T.GetField(n, B)!.SetValue(win, v);
            void Go()
            {
                T.GetMethod("HelpImprove", B)!.Invoke(win, new object[] { Environment.TickCount64 });
                Wait(1200);
            }

            Config.ReadOnly = false;
            var wc = (Config)G("_config")!;
            wc.CommunityUrl = c.CommunityUrl;
            (wc.Improve, wc.ImproveAsked, wc.ImproveId, wc.ImproveSent) = (false, false, "", default);
            var sens = (Sensors)G("_sensors")!;
            (sens.Cpu, sens.Gpu) = (new Part("Intel Core i5-8400", null, 0, ""), new Part("NVIDIA GeForce GTX 1060", null, 0, ""));
            Is(sens.Cpu != null && sens.Gpu != null, "parts set");
            Set("_tick", Convert.ChangeType(400, T.GetField("_tick", B)!.FieldType));
            Go();
            Is(G("_improveForm") == null, "not in the first two minutes");
            Set("_tick", Convert.ChangeType(500, T.GetField("_tick", B)!.FieldType));
            Set("_inGame", true);
            Go();
            Is(G("_improveForm") == null, "not in a game");
            Set("_inGame", false);
            if (Improve.Quiet())
            {
                Go();
                var q = (ImproveForm? )G("_improveForm");
                Is(q is { IsDisposed: false }, "asks");
                Set("_inGame", true);
                Go();
                Is(q!.IsDisposed && !wc.ImproveAsked, "goes away when a game starts");
                Set("_inGame", false);
                Go();
                Is(G("_improveForm")is ImproveForm { IsDisposed: true }, "not twice in one run");
            }
            else
                Console.WriteLine("something fills the screen now: asking not tried");
            int n0 = Rows(db);
            wc.ImproveAsked = true;
            Go();
            Is(Rows(db) == n0, "no: nothing is sent");
            wc.Improve = true;
            Set("_inGame", true);
            Go();
            Is(Rows(db) == n0, "not during a game");
            Set("_inGame", false);
            Go();
            Wait(800);
            Is(Rows(db) == n0 + 1, "sent after the game");
            var at = wc.ImproveSent;
            Is(at != default, "noted");
            Go();
            Is(wc.ImproveSent == at, "not again");
        }
        finally
        {
            server.Kill();
        }

        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }
}
