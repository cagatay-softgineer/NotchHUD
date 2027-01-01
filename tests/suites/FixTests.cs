using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace NotchHUD;
sealed class FakeHost : ISettingsHost
{
    public void ArrangeCockpit()
    {
    }

    public string LinkState(string w) => w == "obs" ? "Connected" : w == "twitch" ? "" : "Not set up yet";
    public string PhoneAddress => "http://192.168.1.2:8787/abc/";
    public string PhoneTrouble => "";
    public Config Config { get; } = new();

    public FakeHost()
    {
        Config.Upgrade();
    }

    public string ProfileInUse => Config.ActiveProfile;
    public bool ProfileByGame => false;
    public (string Key, string Name)? CurrentGame => null;

    public int Changes;
    public string Asked = "";
    public void Changed() => Changes++;
    public void ShowLayoutChange()
    {
    }

    public void UseProfile(string n, bool b = false, bool a = false)
    {
    }

    public void AddProfile(Profile p, bool u)
    {
        Config.Profiles.Add(p);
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
    public void ToggleCockpit() => Config.Cockpit = !Config.Cockpit;
    public void OpenGames()
    {
    }

    public System.Text.Json.Nodes.JsonObject ImproveMessage(string id) => new();
    public void ShowProblems(string id = "") => Asked = "x" + id;
}

static class FixTestsMain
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

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static IEnumerable<Control> Tree(Control c)
    {
        foreach (Control x in c.Controls)
        {
            yield return x;
            foreach (var y in Tree(x))
                yield return y;
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Directory.CreateDirectory(Log.Folder);
        if (!Log.Folder.Contains("NotchHUD-tests"))
            return 9;
        foreach (var f in Directory.GetFiles(Log.Folder))
            File.Delete(f);
        string F(string n) => Path.Combine(Log.Folder, n);
        if (a.Length > 0 && a[0] == "combo")
        {
            var host = new FakeHost();
            using var sf = new SettingsForm(host);
            sf.Show();
            for (int r = 0; r < 30; r++)
            {
                sf.Open("Layout");
                Application.DoEvents();
                var cb = Tree(sf).OfType<ComboBox>().First(x => !x.IsDisposed);
                cb.Focus();
                PostMessage(cb.Handle, 0x100, (IntPtr)(r % 2 == 0 ? 0x28 : 0x26), IntPtr.Zero);
                for (int i = 0; i < 20; i++)
                {
                    Application.DoEvents();
                    Thread.Sleep(2);
                }

                GC.Collect();
            }

            Console.WriteLine("combo survived, page now shows " + Tree(sf).OfType<ComboBox>().Count() + " list");
            return 0;
        }

        // ---- guide: every entry complete, unique, plain
        Is(Guide.All.Select(h => h.Id).Distinct().Count() == Guide.All.Length, "unique ids");
        foreach (var h in Guide.All)
        {
            Is(h.Title.Length is> 5 and < 70, "title " + h.Id);
            Is(h.Why.Length > 40 && h.Why.EndsWith('.'), "why " + h.Id);
            Is(h.Fix.Length > 0 && h.Fix.All(f => f.Length > 8 && (f.EndsWith('.') || f.Contains("winget") || f.Contains("/RestoreHealth"))), "fix " + h.Id + ": " + string.Join("|", h.Fix));
            Is(h.Link.Length == 0 || h.LinkText.Length > 0, "link " + h.Id);
        }

        // drives are judged by what they state about themselves
        Is(Sensors.DriveHeat(72, 81) == 1 && Sensors.DriveHeat(70, 81) == 0 && Sensors.DriveHeat(81, 81) == 2, "an NVMe drive that is made for 81 degrees");
        Is(Sensors.DriveHeat(70, null) == 2 && Sensors.DriveHeat(61, 0) == 1 && Sensors.DriveHeat(59, 200) == 0, "one that states nothing believable");
        Is(Sensors.Spare(0, 0) == null && Sensors.Spare(0, null) == null, "spare blocks not reported");
        Is(Sensors.Spare(0, 10) == 2 && Sensors.Spare(10, 10) == 2 && Sensors.Spare(4, null) == 2 && Sensors.Spare(20, 10) == 1 && Sensors.Spare(100, 10) == 0 && Sensors.Spare(8, 5) == 1, "spare blocks against the minimum");
        Is(Guide.Find("fan:N9/Fan #2")?.Id == "fan" && Guide.Find("nope") == null && Guide.Find("drive-temp:Samsung")?.Id == "drive-temp", "found by key");
        Is(Guide.ToMarkdown().Split("**Why:**").Length == Guide.All.Length + 1, "document holds all");
        // every alert key and id in the source has an entry
        if (a.Length > 0 && Directory.Exists(a[0]))
        {
            var own = new[]
            {
                "ext",
                "music",
                "app",
                "boost",
                "update",
                "recovered",
                "change",
                "hardware",
                "bench",
                "profile",
                "always",
                "report",
                "here",
                "heat",
                "week",
                "mode"
            };
            foreach (var file in Directory.GetFiles(a[0], "*.cs"))
            {
                string t = File.ReadAllText(file);
                foreach (System.Text.RegularExpressions.Match mt in System.Text.RegularExpressions.Regex.Matches(t, "new Alert\\(\"([^\"]+)\"|Problems\\.(?:Going|Happened|Over)\\(\"([^\"]+)\"|help = (?:\\w+ \\? )?\"([^\"]+)\"|\"(pre-[a-z]+)\"|new HealthItem\\(\\$?\"([^\":{]+)"))
                {
                    string id = mt.Groups.Cast<System.Text.RegularExpressions.Group>().Skip(1).First(g => g.Success).Value;
                    if (id == "winevent" || id == "drive-" || id.StartsWith("hw-") || own.Contains(id))
                        continue;
                    Is(Guide.Find(id) != null, $"{Path.GetFileName(file)}: no entry for '{id}'");
                }
            }
        }

        // ---- register
        Problems.Clear();
        Problems.Happened("stutter", "Stutter: 3", 1, game: "G");
        Problems.Happened("stutter", "Stutter: 5", 1, game: "G");
        Is(Problems.Snapshot()is { Count: 1 } l1 && l1[0].Count == 2 && l1[0].What == "Stutter: 5", "same problem counted");
        Problems.Going("own-save", "x", 2, tell: true, same: "a");
        Problems.Going("own-save", "x2", 2, tell: true, same: "a");
        Is(Problems.TakeNews()?.Id == "own-save" && Problems.TakeNews() == null, "told once");
        Is(Problems.Snapshot()[0].Id == "own-save" && Problems.Snapshot()[0].Count == 1, "what is wrong now comes first");
        Is(Problems.Unread == 2, "unread");
        Problems.MarkRead();
        Is(Problems.Unread == 0, "read");
        Problems.Over("own-save", "b");
        Is(Problems.Snapshot()[0].Open, "another one's end is not this one's");
        Problems.Over("own-save", "a");
        Is(Problems.Snapshot().Single(p => p.Id == "own-save").Solved, "solved");
        Problems.Going("own-save", "again", 2, tell: true, same: "a");
        Is(Problems.TakeNews() != null && Problems.Snapshot()[0] is { Count: 2, Solved: false }, "back again");
        Problems.Going("own-fps", "gone soon", 2, tell: true);
        Problems.Over("own-fps");
        Is(Problems.TakeNews() == null, "over before it was shown");
        for (int i = 0; i < 200; i++)
            Problems.Happened("win-crash", "c" + i, 1, same: "app" + i);
        Is(Problems.Snapshot().Count <= 80 && Problems.Snapshot().Any(p => p.Id == "own-save"), "list stays short and keeps what is still wrong");
        Problems.Note(new Alert("music", "a", "b", Color.Red), "");
        Is(!Problems.Snapshot().Any(p => p.Id == "music"), "a song is no problem");
        Problems.Clear();
        Parallel.For(0, 2000, i =>
        {
            Problems.Happened("hog", "h" + i, 1, same: "s" + i % 90);
            Problems.Going("ram", "r");
            if (i % 7 == 0)
                Problems.Over("ram");
            Problems.Snapshot();
        });
        Is(Problems.Snapshot().Count <= 80, "many threads");
        Problems.Clear();
        // ---- crash reasons, with the codes and modules seen on real PCs
        void C(string app, string code, string mod, string part, string fix = "")
        {
            var r = Explain.Crash(app, code, mod);
            Is((r.Short + " " + r.Why).Contains(part) && (fix == "" || r.Fix.Any(f => f.Contains(fix))) && r.Fix.Length > 0 && r.Why.EndsWith('.') && r.Short.Length is> 5 and < 75, $"{code} {mod}: {r.Short} | {r.Why}");
        }

        C("Game", "c0000005", "atio6axx.dll", "AMD graphics driver", "clean installation");
        C("Game", "c0000005", "nvwgf2umx.dll", "NVIDIA graphics driver");
        C("Game", "c0000005", "igd10iumd64.dll", "Intel graphics driver");
        C("BorderlandsGOTY", "c0000005", "BorderlandsGOTY.exe", "its own code", "verify");
        C("BorderlandsGOTY", "80000004", "BorderlandsGOTY.exe", "trainer");
        C("x", "c0000005", "ntdll.dll", "fault is most likely in the program");
        C("x", "c0000374", "unknown", "code Windows cannot name");
        C("x", "c0000005", "wosc.dll_unloaded", "wosc.dll after that had been removed");
        C("x", "c0000005", "bink2w32.dll", "plays its videos");
        C("x", "c00001ad", "dwmcore.dll", "memory", "page file");
        C("x", "c00000fd", "d3d9.dll", "DirectX");
        C("x", "c0000005", "RTSSHooks64.dll", "RivaTuner");
        C("x", "c0000005", "MSVCP140.dll", "Visual C++", "Visual C++");
        C("x", "c0000135", "", "missing");
        C("x", "C000007B", "a.dll", "32-bit");
        C("x", "0xc0000006", "a.exe", "drive");
        C("x", "c000001d", "x.exe", "instruction", "AVX");
        C("javaw", "c0000005", "jvm.dll", "Java", "hs_err");
        C("x", "e0434352", "KERNELBASE.dll", ".NET");
        C("x", "deadbeef", "y.dll", "deadbeef");
        C("x", "", "", "unknown");
        C("t6sp", "80000026", "t6sp.exe", "not handled");
        // ---- blue screens
        void St(uint c, string part)
        {
            var r = Explain.Stop(c);
            Is((r.Short + r.Why).Contains(part) && r.Fix.Length > 1, $"{c:X}: {r.Short}");
        }

        St(0x116, "VIDEO_TDR_FAILURE");
        St(0x1000007E, "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED");
        St(0x124, "processor");
        St(0x1A, "memory");
        St(0x7A, "drive");
        St(0x9F, "sleep");
        St(0xEF, "part of Windows");
        St(0x9999, "0x9999");
        Is(Explain.StopCode("0x00000116 (0xffff, 0x1)") == 0x116 && Explain.StopCode("none") == 0 && Explain.StopCode("0x") == 0, "code read");
        Is(Explain.Hang("141", "WATCHDOG")is { Severity: 2, Id: "win-gpu-crash" }, "141 is serious");
        Is(Explain.Hang("193", "WATCHDOG").Severity == 1 && Explain.Hang("1cc", "ResourceTimeout").Severity == 1, "reports are not");
        Is(Explain.Hang("", "").Reason.Why.Contains("no code"), "no code");
        Is(WinEvents.DumpOf(@"\\?\C:\Windows\LiveKernelReports\WATCHDOG\WATCHDOG-20261128-0242.dmp" + "\r\n" + @"\\?\C:\x.xml")is { name: "WATCHDOG-20261128-0242.dmp", made: { } dm } && dm == new DateTime(2026, 11, 28, 2, 42, 0), "dump time");
        Is(WinEvents.DumpOf("nothing").made == null && WinEvents.DumpOf("a-20269999-9999.dmp").made == null && WinEvents.DumpOf("W-20261128-0242-01.dmp").made != null, "odd dump names");
        // ---- cut short
        var t0 = new DateTime(2026, 12, 17, 11, 17, 0);
        Explain.LogEntry E(double min, string p, int id, params string[] d) => new(t0.AddMinutes(min), p, id, d);
        const string KP = "Microsoft-Windows-Kernel-Power", BS = "Microsoft-Windows-WER-SystemErrorReporting";
        string own2 = @"C:\N\NotchHUD.exe";
        string W(params Explain.LogEntry[] l) => Explain.CutShort(t0, l, own2).Short;
        Is(W(E(100, KP, 41, "0")) == "the PC lost power or reset", "power");
        Is(W(E(100, KP, 41, "278")).Contains("VIDEO_TDR"), "41 with a code");
        Is(W(E(5, KP, 41, "0"), E(5.5, BS, 1001, "0x0000001a (0x1)")).Contains("MEMORY_MANAGEMENT"), "41 and report");
        Is(W(E(.5, "User32", 1074, @"C:\Windows\SystemApps\M\StartMenuExperienceHost.exe (9800X3D)", "9800X3D")) == "the PC was shut down", "user");
        Is(W(E(.5, "User32", 1074, @"C:\Windows\servicing\TrustedInstaller.exe (PC)")).Contains("update"), "update");
        Is(W(E(.5, "User32", 1074, @"C:\Tool\Foo.exe (PC)")) == "Foo restarted the PC", "program");
        string[] crash = new string[15];
        Array.Fill(crash, "");
        crash[10] = own2;
        Is(W(E(.4, "Application Error", 1000, crash)) == "NotchHUD crashed", "own crash");
        crash = (string[])crash.Clone();
        crash[10] = @"C:\Other\NotchHUD.exe";
        Is(W(E(.4, "Application Error", 1000, crash)).Contains("closed from outside"), "another program's crash");
        Is(W() == "NotchHUD was closed from outside", "nothing logged");
        Is(W(E(300, "User32", 1074, @"C:\Windows\explorer.exe (PC)"), E(400, KP, 41, "0")).Contains("closed from outside"), "a proper shutdown hours later is not it");
        Is(W(E(-60, KP, 41, "0")).Contains("closed from outside"), "older ones do not count");
        Is(W(E(1, "Application Error", 1000)).Contains("closed"), "event without data");
        Is(Explain.ReadStops(DateTime.Now.AddDays(-20)).Count(e => e.Id == 41) >= (a.Length > 1 ? 1 : 0), "reads the real log");
        // ---- files and downloads
        Is(Explain.File(new IOException("x", unchecked((int)0x80070070))).Short == "the disk is full", "full");
        Is(Explain.File(new IOException("x", unchecked((int)0x80070020))).Short.Contains("another program"), "open");
        Is(Explain.File(new UnauthorizedAccessException()).Fix.Any(f => f.Contains("Controlled folder")), "denied");
        Is(Explain.File(new DirectoryNotFoundException()).Short.Contains("folder"), "folder");
        Is(Explain.File(new Exception("Odd.")).Why == "Windows says: Odd.", "else");
        Is(Explain.Download(new HttpRequestException("x", null, HttpStatusCode.Forbidden)).Why.Contains("limits"), "rate");
        Is(Explain.Download(new HttpRequestException("x")).Short.Contains("cannot be reached"), "offline");
        Is(Explain.Download(new HttpRequestException("x", null, HttpStatusCode.BadGateway)).Why.Contains("502"), "502");
        Is(Explain.Download(new TaskCanceledException()).Short.Contains("slow"), "stall");
        Is(Explain.Download(new InvalidDataException("bad sum")).Short == "bad sum", "checksum");
        Is(Explain.Download(new IOException("x", unchecked((int)0x80070070))).Short == "the disk is full", "full while updating");
        Is(Explain.Tracing(new UnauthorizedAccessException()).Short.Contains("administrator") && Explain.Tracing(new COMException("x", unchecked((int)0x800705AA))).Short.Contains("too many") && Explain.Tracing(null).Short.Contains("another program"), "tracing");
        // ---- saved files
        Problems.Clear();
        File.WriteAllText(F("history.json"), "[{\"Game\":\"A\"");
        File.WriteAllText(F("history.json.bak"), JsonSerializer.Serialize(new List<SessionRecord> { new() { Game = "A", Exe = "a", Seconds = 100 } }));
        Is(SafeFile.Read<List<SessionRecord>>(F("history.json"))is { Count: 1 }, "backup used");
        Is(File.Exists(F("history.json.damaged")) && Problems.Snapshot().Single().What.Contains("the copy from the save before is in use"), "and said: " + Problems.Snapshot().FirstOrDefault()?.What);
        File.WriteAllText(F("history.json.bak"), "{{{");
        Problems.Clear();
        Is(SafeFile.Read<List<SessionRecord>>(F("history.json")) == null && Problems.Snapshot().Single()is { Level: 2 } dd && dd.What.Contains("starts empty"), "both damaged");
        Is(File.ReadAllText(F("history.json.damaged")).StartsWith("[{") && File.ReadAllText(F("history.json.bak.damaged")) == "{{{", "both kept apart");
        Problems.Clear();
        Is(SafeFile.Read<Config>(F("none.json")) == null && Problems.Snapshot().Count == 0, "a missing file is no problem");
        File.WriteAllText(F("lock.json"), "[1,2,3]");
        using (var hold = new FileStream(F("lock.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Is(SafeFile.Read<List<int>>(F("lock.json")) == null && Problems.Snapshot().Single().What.Contains("could not be read"), "locked for long");
        }

        SafeFile.Write(F("lock.json"), "[9]");
        Is(Directory.GetFiles(Log.Folder, "lock.json.unread-*")is [var kept] && File.ReadAllText(kept) == "[1,2,3]" && File.ReadAllText(F("lock.json")) == "[9]", "the unread file is put aside, not overwritten");
        SafeFile.Write(F("lock.json"), "[10]");
        Is(Directory.GetFiles(Log.Folder, "lock.json.unread-*").Length == 1 && File.ReadAllText(F("lock.json.bak")) == "[9]", "only once");
        Problems.Clear();
        {
            var hold = new FileStream(F("brief.json"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            hold.Write("[7]"u8);
            hold.Flush();
            Task.Run(() =>
            {
                Thread.Sleep(250);
                hold.Dispose();
            });
            Is(SafeFile.Read<List<int>>(F("brief.json"))is [7] && Problems.Snapshot().Count == 0, "locked for a moment: waits");
        }

        Problems.Clear();
        foreach (var f in Directory.GetFiles(Log.Folder, "history.json*"))
            File.Delete(f);
        History.All();
        File.WriteAllText(F("history.json"), "[]");
        using (var hold = new FileStream(F("history.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            History.Add(new SessionRecord { Game = "Kept", Exe = "k", Seconds = 100, Start = DateTime.Now });
            Is(Problems.Snapshot().Any(p => p.Id == "own-save" && p.Open && p.What.Contains("the history")), "failed save is said: " + Problems.Snapshot().FirstOrDefault()?.What);
        }

        History.Retry();
        Is(File.ReadAllText(F("history.json")).Contains("Kept") && Problems.Snapshot().Single(p => p.Id == "own-save").Solved, "and tried again until it works");
        {
            var c = new Config();
            c.Upgrade();
            File.WriteAllText(F("config.json"), "{}");
            using (var hold = new FileStream(F("config.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                c.Accent = "Ember";
                c.Save();
                c.Flush();
            }

            Is(!File.ReadAllText(F("config.json")).Contains("Ember"), "locked");
            typeof(Config).GetField("_retryAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(c, 0L);
            c.Flush();
            Is(File.ReadAllText(F("config.json")).Contains("Ember"), "settings saved on the second try");
            File.WriteAllText(F("config.json"), "{\"Told\":null,\"Hotkeys\":null}");
            Is(Config.Load().Told.Count == 0, "null in the file");
        }

        // ---- recovered session
        Problems.Clear();
        History.SaveUnfinished(new SessionRecord { Game = "G", Exe = "g", Seconds = 500, Start = DateTime.Now.AddHours(-1), Avg = 60, Low1 = 40, Note = "Smooth session at 60 FPS." });
        File.SetLastWriteTime(F("session.json"), t0);
        var lost = History.RecoverUnfinished()!;
        Is(lost.CutShort && History.LostAt == t0, "last save time " + History.LostAt);
        History.Explained(lost, Explain.CutShort(t0, new[] { E(9, KP, 41, "0") }, own2));
        Is(lost.Note.EndsWith("Cut short: the PC lost power or reset.") && SessionReport.Explain(lost).Any(x => x.text.Contains("Reason: the PC lost power or reset. If you held")), "report: " + SessionReport.Explain(lost)[0].text);
        Is(File.ReadAllText(F("history.json")).Contains("CutReason"), "stored");
        File.WriteAllText(F("session.json"), "{broken");
        if (File.Exists(F("session.json.bak")))
            File.Delete(F("session.json.bak"));
        Is(History.RecoverUnfinished() == null && Problems.Snapshot().Any(p => p.What.Contains("so it is lost")), "an unreadable one is said");
        // ---- updates
        string wk = F("update");
        void U(string? log, string? exp)
        {
            if (Directory.Exists(wk))
                Directory.Delete(wk, true);
            Directory.CreateDirectory(wk);
            if (log != null)
                File.WriteAllText(Path.Combine(wk, "install.log"), log);
            if (exp != null)
                File.WriteAllText(Path.Combine(wk, "expected.txt"), exp);
        }

        var v18 = new Version(1, 8, 0);
        U("installed v1.8.0", "v1.8.0");
        Is(Updater.LastResult(wk, v18)is { Ok: true, Text: "v1.8.0" }, "worked");
        U("installed v1.9.0", "v1.9.0");
        Is(Updater.LastResult(wk, v18)is { Ok: false } u1 && u1.Text.Contains("still running"), "old one still runs");
        U(null, "v1.9.0");
        Is(Updater.LastResult(wk, v18)is { Ok: false } u2 && u2.Text.Contains("never installed"), "script never ran");
        U("Copy-Item : Access to the path 'x' is denied.\r\nmore", "v1.9.0");
        Is(Updater.LastResult(wk, v18)is { Ok: false } u3 && u3.Why.Contains("virus scanner"), "denied");
        U("setup exited with code 5", "v1.9.0");
        Is(Updater.LastResult(wk, v18)is { Ok: false } u4 && u4.Why.Contains("installer"), "setup");
        U("", "v1.9.0");
        Is(Updater.LastResult(wk, v18)is { Ok: false } u5 && u5.Text.Length > 5, "empty log");
        U(null, null);
        Is(Updater.LastResult(wk, v18) == null, "nothing there");
        U("installed v1.8.0", null);
        Is(Updater.LastResult(wk, v18)?.Ok == true, "updated by a version without expected.txt");
        Directory.Delete(wk, true);
        Is(Updater.LastResult(wk, v18) == null, "no folder");
        // ---- a trace that somebody ended, told in two ways
        var gone = new System.Runtime.InteropServices.COMException("The instance name passed was not recognized as valid by a WMI data provider.", unchecked((int)0x80071069));
        Is(Explain.TraceGone(gone) && Explain.Tracing(gone).Short == Explain.Tracing(null).Short && Explain.Tracing(null).Short.Contains("another program"), "an ended trace is no riddle: " + Explain.Tracing(gone).Short);
        Is(!Explain.TraceGone(new UnauthorizedAccessException()) && Explain.Tracing(new UnauthorizedAccessException()).Short.Contains("administrator"), "missing rights are something else");
        // ---- start with Windows
        string xml = File.ReadAllText(Path.Combine(TestRunner.Data, "task.xml"));
        Is(Autostart.CommandOf(xml) == @"C:\Program Files\NotchHUD\NotchHUD.exe", "command " + Autostart.CommandOf(xml));
        var better = Autostart.Corrected(xml);
        Is(better != null && better.Contains("<DisallowStartIfOnBatteries>false") && better.Contains("<StopIfGoingOnBatteries>false") && better.Contains("<ExecutionTimeLimit>PT0S") && better.Contains("HighestAvailable") && better.Contains("LogonTrigger"), "corrected, rest kept");
        Is(Autostart.Corrected(better!) == null, "right already: left alone");
        if (a.Length > 2)
            File.WriteAllText(a[2], better!, System.Text.Encoding.Unicode);
        // ---- network
        Alert? N(float avg, float jit, float loss, float r, float rl, int way, bool conn = true)
        {
            using var n = new NetProbe();
            return n.Judge(avg, jit, loss, r, rl, way, true, conn);
        }

        float NaN = float.NaN;
        Problems.Clear();
        Is(N(20, 2, 0, 1, 0, 0) == null, "fine");
        Is(N(200, 5, 0, 1, 0, 0)?.Key == "net-internet", "slow line");
        Is(N(200, 5, 0, 60, 0, 0)?.Key == "net-router", "slow router");
        Is(N(200, 5, 0, NaN, 0, 0)?.Key == "net-internet", "a router that never answers pings is not blamed");
        Is(N(NaN, 0, 100, 1, 0, 0) == null, "not known yet");
        Is(N(NaN, 0, 100, 1, 0, 1) == null && Problems.Snapshot().Any(p => p.Id == "net-noping" && p.Level == 0), "blocked pings are no lag");
        Is(N(NaN, 0, 100, 1, 0, 2)is { Key: "net-offline" } o1 && o1.Detail.Contains("router answers"), "line down");
        Is(N(NaN, 0, 100, NaN, 100, 2, false)is { Key: "net-offline" } o2 && o2.Detail.Contains("not connected"), "cable out");
        N(20, 2, 0, 1, 0, 0);
        Is(Problems.Snapshot().Where(p => p.Id.StartsWith("net-")).All(p => p.Solved), "back online");
        // ---- likely reasons
        using var m = new Sensors();
        m.CpuTemp = 60;
        m.GpuTemp = 60;
        m.GpuLoad = 97;
        m.CpuMaxThread = 50;
        m.VramTotalMB = 4096;
        m.VramUsedMB = 2000;
        m.RamTotalGB = 32;
        m.RamUsedGB = 12;
        Is(Advisor.Likely(m, 95) == ("", ""), "nothing stands out");
        void L(Action set, Action undo, string part)
        {
            set();
            var x = Advisor.Likely(m, 95);
            Is(x.Short.Contains(part) && x.Why.EndsWith('.'), part + ": " + x);
            undo();
        }

        L(() => m.CpuThrottle = "thermal", () => m.CpuThrottle = "", "processor is overheating");
        L(() => m.GpuThrottle = "thermal", () => m.GpuThrottle = "", "graphics card is overheating");
        L(() => m.VramUsedMB = 4090, () => m.VramUsedMB = 2000, "video memory");
        L(() => m.RamUsedGB = 30, () => m.RamUsedGB = 12, "memory is nearly full");
        L(() =>
        {
            m.HogPct = 20;
            m.HogName = "chrome";
        }, () =>
        {
            m.HogPct = 0;
            m.HogName = "";
        }, "chrome is busy");
        L(() => m.DiskReadMBs = 50, () => m.DiskReadMBs = 0, "disk");
        L(() => m.CpuMaxThread = 99, () => m.CpuMaxThread = 50, "core");
        // ---- report lines all carry a fix when something was wrong
        var rec = new SessionRecord
        {
            Game = "G",
            Exe = "g",
            Start = DateTime.Now,
            Seconds = 1800,
            Avg = 60,
            Low1 = 20,
            Stutters = 90,
            Freezes = 3,
            MaxCpuTemp = 95,
            MaxGpuTemp = 90,
            AvgPing = 150,
            MaxPing = 400,
            PingLoss = 5,
            ThrottleSeconds = 100,
            ThrottleWhat = "CPU heat",
            CutShort = false,
            Events = new()
            {
                "1:00  Game froze · 1.5 s without a new frame · video memory is full",
                "2:00  Game froze · 1.5 s without a new frame",
                "5:00  Windows: Graphics card stopped answering · the graphics card stopped answering",
                "6:00  Windows: Hardware error, corrected · x",
                "30:00  Windows: g crashed · in the AMD graphics driver"
            }
        };
        var ex = SessionReport.Explain(rec);
        foreach (var x in ex.Where(x => x.level == 2))
            Is(x.text.TrimEnd('.').Contains('.') && x.text.EndsWith('.'), "needs a fix: " + x.text);
        Is(ex.Any(x => x.text.Contains("video memory is full. Lower texture quality.")), "freeze cause");
        Is(ex.Any(x => x.text.Contains("in the AMD graphics driver")), "crash reason");
        Is(ex.Any(x => x.text.StartsWith("Windows logged 1 serious error ")), "a corrected error is not serious");
        foreach (var x in ex)
            Console.WriteLine($"  [{x.level}] {x.text}");
        // ---- frame trace without rights: says why, tries again, keeps time running forwards
        Problems.Clear();
        using (var ft = new FrameTracker())
        {
            var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            T Get<T>(string n) => (T)typeof(FrameTracker).GetField(n, BF)!.GetValue(ft)!;
            void Set(string n, object v) => typeof(FrameTracker).GetField(n, BF)!.SetValue(ft, v);
            ft.Start();
            ft.Watch();
            if (ft.Error != null)
            {
                Console.WriteLine("  no right to trace here: " + ft.Error);
                Is(Problems.Snapshot().SingleOrDefault(p => p.Id == "own-fps")is { Level: 2 }, "no rights are said");
            }
            else
            {
                string name = (string)typeof(FrameTracker).GetField("SessionName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
                Is(name.StartsWith("NotchHUD-Test"), "own trace name");
                Is(Problems.Snapshot().Count == 0, "started without trouble");
                Thread.Sleep(500);
                using (var pr = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("logman.exe", $"stop {name} -ets") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!)
                {
                    pr.StandardOutput.ReadToEnd();
                    pr.WaitForExit();
                    Is(pr.ExitCode == 0, "stopped from outside");
                }

                for (int i = 0; i < 60 && !Get<bool>("_down"); i++)
                    Thread.Sleep(100);
                Is(Get<bool>("_down"), "notices that the trace was stopped");
                ft.Watch();
                Is(Problems.Snapshot().SingleOrDefault()is { Id: "own-fps", Open: true } pf && pf.What.Contains("another program"), "and says it: " + Problems.Snapshot().FirstOrDefault()?.What);
                Is(Problems.TakeNews() == null, "first time without a pop-up");
                ft.Watch();
                Is(Get<int>("_tries") == 0, "waits before trying again");
                Set("_downSince", Environment.TickCount64 - 6000);
                ft.Watch();
                Is(Get<int>("_tries") == 1 && !Get<bool>("_down") && ft.EventsSeen >= 0, "started again");
                Is(Get<double>("_tsBase") > 400, "time goes on");
                Interlocked.Add(ref ft.EventsSeen, 500);
                ft.Watch();
                Is(ft.Error == null && Problems.Snapshot().Single().Solved, "solved once frames arrive");
            }
        }

        Problems.Clear();
        using (var ft = new FrameTracker())
        {
            ft.Present(77, 1000, 1000, true);
            ft.Present(77, 1016, 1016, true);
            Is(ft.TryGet(77, new float[20000], false, out _), "still counts");
        }

        foreach (bool restart in new[]
        {
            false,
            true
        }

        )
            using (var ft = new FrameTracker())
            {
                double t = 1000;
                void Run(int n)
                {
                    for (int i = 0; i < n; i++)
                    {
                        t += 16;
                        ft.Present(88, t, (long)t, true);
                    }
                }

                Run(400);
                if (restart)
                    ft.Restart();
                t += 2500;
                Run(400);
                ft.TryGet(88, new float[20000], false, out var fs);
                Is(restart ? fs.FreezeSeq == 0 : fs.FreezeSeq == 1, $"a gap from starting the trace again is no freeze (restart {restart}: {fs.FreezeSeq})");
            }

        // ---- sensors that hang or fail
        Problems.Clear();
        {
            using var s = new Sensors();
            var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            s.Watch();
            Is(Problems.Snapshot().Count == 0, "not started");
            typeof(Sensors).GetField("_timer", B)!.SetValue(s, new System.Threading.Timer(_ =>
            {
            }, null, -1, -1));
            typeof(Sensors).GetField("_lastPoll", B)!.SetValue(s, Environment.TickCount64 - 60_000);
            s.CpuTemp = 50;
            s.Watch();
            Is(float.IsNaN(s.CpuTemp) && Problems.Snapshot().Single().What.Contains("have not answered for 60 seconds"), "stuck: blank, and said");
            s.Woke();
            Problems.Clear();
            s.Watch();
            Is(Problems.Snapshot().Count == 0, "after sleep no alarm");
        }

        // ---- windows
        Problems.Clear();
        Problems.Happened("win-crash", "Game crashed: in the AMD graphics driver", 1, "Because.", new[] { "Do this.", "Then that." }, "Game");
        Problems.Going("own-save", "Could not save the history", 2);
        using (var f = new ProblemsForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ShowInTaskbar = false
        }

        )
        {
            f.Show();
            Application.DoEvents();
            var list = Tree(f).OfType<ListView>().Single();
            Is(list.Items.Count == 2 && f.Reading.Contains("Could not save the history") && f.Reading.Contains("HOW TO FIX IT"), "window explains the first");
            f.Select("win-crash");
            Application.DoEvents();
            Is(f.Reading.Contains("Because.") && f.Reading.Contains("2.  Then that."), "own reason and steps");
            f.Select("vsync");
            Application.DoEvents();
            Is(f.Reading.StartsWith("V-Sync is halving") && list.Items.Count == Guide.All.Length, "guide for one that did not happen");
            f.Select("bogus");
        }

        Problems.Clear();
        using (var f = new ProblemsForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ShowInTaskbar = false
        }

        )
        {
            f.Show();
            Application.DoEvents();
            Is(f.Reading.Contains("listed here"), "empty window says what it is for");
        }

        {
            // Thrown away without being closed: its timer must not go on filling a list that is gone.
            var f = new ProblemsForm();
            var timer = (System.Windows.Forms.Timer)typeof(ProblemsForm).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(f)!;
            bool ran = timer.Enabled;
            f.Dispose();
            Is(ran && !timer.Enabled, "a window thrown away stops looking for problems");
        }

        // ---- real events on this PC
        using (var we = new WinEvents())
        {
            we.Start();
            Thread.Sleep(6000);
            var hang = we.Recent.Where(x => x.Dump.Length > 0).ToList();
            Console.WriteLine($"  events in the last day: {we.Recent.Count}, driver reports {hang.Count}: {string.Join(" / ", we.Recent.Take(6).Select(x => x.Title + ": " + x.Detail))}");
            Is(hang.All(x => x.Time > DateTime.Now.AddDays(-1).AddMinutes(-1)), "old reports sent again are left out");
            Is(we.Recent.All(x => x.Help.Length > 0 && Guide.Find(x.Help) != null && x.Detail.Length > 0), "each has a reason");
        }

        // ---- long alerts stay on the screen; document is current
        {
            using var nw = new NotchWindow();
            var B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object? Call(string n, params object[] x) => typeof(NotchWindow).GetMethod(n, B)!.Invoke(nw, x);
            var row = (System.Collections.IList)typeof(NotchWindow).GetField("_row", B)!.GetValue(nw)!;
            var cfg = (Config)typeof(NotchWindow).GetField("_config", B)!.GetValue(nw)!;
            cfg.Scale = 1.5;
            Call("PreparePreview");
            Call("EnsureFonts");
            var it = typeof(NotchWindow).GetNestedType("Item", System.Reflection.BindingFlags.NonPublic)!;
            object Text(string t)
            {
                var o = Activator.CreateInstance(it)!;
                it.GetField("Kind")?.SetValue(o, Enum.Parse(it.GetField("Kind")!.FieldType, "Text"));
                it.GetField("A")?.SetValue(o, t);
                return o;
            }

            foreach (float scr in new[]
            {
                800f,
                1366f,
                3840f
            }

            )
            {
                row.Clear();
                row.Add(Text("Title of an alert"));
                row.Add(Text("The reading that made it happen, 7.9 of 8.0 GB in use · and a reason that goes on for a while, as long as they get · fix: tray menu, Problems and fixes"));
                Call("FitAlert", scr);
                float w = (float)Call("RowWidth", row)!;
                string shown = (string)it.GetField("A")!.GetValue(row[1])!;
                Is(w < scr && shown.Length > 8, $"fits {scr}: {w}");
                Is(scr < 3000 ? shown.EndsWith("…") || w < scr * .9f : shown.EndsWith("fixes"), "shortened only when needed at " + scr + ": " + shown);
            }
        }

        if (a.Length > 0)
            Is(File.ReadAllText(Path.Combine(a[0], "docs", "TROUBLESHOOTING.md")).Replace("\r\n", "\n") == Guide.ToMarkdown().Replace("\r\n", "\n"), "document matches the guide");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
