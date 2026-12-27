using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>
/// Lets the parts that write sentences run on random data, thousands of times, and looks for English left over in
/// every language. The list of texts (tools/texts) says what is in the files; this says what people get to read.
/// </summary>
static class WordsTestsMain
{
    static readonly Regex Word = new(@"(?<![\p{L}'’._]|\p{L}-)\p{L}{2,}(?![\p{L}'’_]|\.exe)", RegexOptions.Compiled);
    static readonly Dictionary<string, (HashSet<string> English, HashSet<string> Own)> Books = new();

    /// <summary>Every word that the language file translates, and every word it has itself.</summary>
    static (HashSet<string> English, HashSet<string> Own) Book(string code)
    {
        if (Books.TryGetValue(code, out var b)) return b;
        using var s = typeof(L).Assembly.GetManifestResourceStream($"lang.{code}.json")!;
        var text = System.Text.Json.JsonDocument.Parse(s).RootElement.GetProperty("text").EnumerateObject().ToList();
        HashSet<string> All(IEnumerable<string> of) => of.SelectMany(t => Word.Matches(t)).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Books[code] = (All(text.Where(t => t.Name != t.Value.GetString()).Select(t => t.Name)), All(text.Select(t => t.Value.GetString()!)));
    }

    // Names in the samples.
    static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase) { "Sample", "Racer", "Trader", "Space", "Block", "World", "Builder", "Arena", "Night", "Hunt", "Older", "Old", "New", "Card", "Shadows", "down", "browser", "Racing", "Drive", "Artist", "Friend", "Friends", "Statistics", "Server", "Graphics", "Pci", "Bus",
        "Competitive", "Case", "fan", "Texture", "pack", "Foliage", "Low", "High", "Audio", "Headset", "Definition", "Device", "Glass", "Ice", "Mint", "Rose", "Violet", "White", "Aurora", "Amber", "Matrix", "Stealth", "Tactical", "Daylight", "Do", "Per", "Phosphor", "up", "watch", "desktop", "Ctrl" };

    /// <summary>The words left in English, or "": they are in the original and in what is shown, but nowhere else in the language.</summary>
    internal static string Left(string from, string shown, string code)
    {
        var (english, own) = Book(code);
        var original = Word.Matches(from).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return string.Join(",", Word.Matches(shown).Select(m => m.Value).Where(w => original.Contains(w) && english.Contains(w) && !own.Contains(w) && !w.StartsWith("DISPLAY") && !Names.Contains(w)).Distinct());
    }

    /// <summary>Every text inside a result, however deep.</summary>
    static void Collect(object? o, HashSet<string> into, int depth = 0)
    {
        if (o == null || depth > 6) return;
        if (o is string s) { if (s.Contains(' ')) into.Add(s); return; }
        var type = o.GetType();
        if (type.IsPrimitive || type.IsEnum || o is DateTime or System.Drawing.Color or SessionRecord or GameInfo or FoundGame) return;
        if (o is IEnumerable list) { foreach (object? x in list) Collect(x, into, depth + 1); return; }
        if (type.Namespace is not ("NotchHUD" or "System")) return;
        foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)) Collect(f.GetValue(o), into, depth + 1);
    }

    internal static SessionRecord Record(Random r, int day, string exe, string game)
    {
        T Of<T>(params T[] x) => x[r.Next(x.Length)];
        string[] causes = { "", Detective.Vram, Detective.Disk, Detective.Core, Detective.Apps, Detective.Memory, Detective.Throttle, Detective.Loading, Detective.Java, Detective.Drivers, Detective.OtherDisk, Detective.Shaders, Detective.Burst, Detective.Timer, "cloudsync being busy" };
        string cause = Of(causes);
        float avg = 40 + r.Next(200);
        bool fits = r.Next(3) > 0;
        return new SessionRecord
        {
            Game = game, Exe = exe, Start = DateTime.Now.Date.AddDays(day - 60).AddHours(20), Kind = r.Next(6) == 0 ? "benchmark" : "session", Seconds = Of(200, 700, 2400, 5400, 11000),
            Avg = avg, Low1 = avg * (.25f + .6f * r.NextSingle()), Low01 = avg * .2f, Stutters = Of(0, 1, 12, 90, 700), Smoothness = r.Next(101),
            StutterCause = cause, StutterLift = cause is Detective.Timer or "" ? 0 : 3.4f, StutterShare = 45, StutterAlso = r.Next(3) == 0 ? Of(causes) : "", StutterAlsoShare = 14,
            StutterMaybe = r.Next(3) == 0 ? Of(causes) : "", StutterUnsure = r.Next(3) == 0 ? Of(causes) : "", Java = Of("", "8 G1 6", "17 G1 8", "21 G1 8", "24 G1 4", "21 ZGC 8"),
            MaxCpuTemp = Of(0, 70, 88, 97), MaxGpuTemp = Of(0, 65, 84, 93), AvgGpuLoad = 30 + r.Next(70), PeakVramMB = Of(0, 3000, 7900), VramTotalMB = 8192, Limit = Of("", "GPU", "CPU", "Cap"),
            ThrottleSeconds = Of(0, 5, 90, 1200), ThrottleWhat = Of("CPU heat", "GPU heat", "GPU power limit"), MaxCpuClockMHz = 5200, AvgPing = Of(0, 24, 90, 160), MaxPing = 240, PingLoss = Of(0, 1, 4),
            LoadingSeconds = Of(0, 40, 300), Loads = Of(0, 1, 5), CutsceneSeconds = Of(0, 100), Cutscenes = Of(0, 1, 3), MenuSeconds = Of(0, 200), Freezes = Of(0, 1, 4),
            CutShort = r.Next(8) == 0, CutReason = "", Cpu = fits ? "Sample CPU" : "Older CPU", Gpu = fits ? "NVIDIA GeForce RTX 3060" : "NVIDIA GeForce GTX 1060",
            App = Of("", "3.4.2", "3.4.6"), Driver = day < 30 ? "1.0" : "2.0", GameVersion = day < 40 ? "1.1" : "1.2", Windows = day < 50 ? "26100" : "26200",
            Busy = r.Next(2) == 0 ? new() { ["cloudsync"] = 900, ["browser"] = 60 } : new(), LowMemorySeconds = Of(0, 0, 2000), Held95 = avg * .7f,
            Forecasts = r.Next(2) == 0 ? new() { [r.Next(2) == 0 ? "cpu-rising" : "vram-rising"] = new[] { 3, r.Next(4) } } : new(),
        };
    }

    static SanityReport? _check;

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Config.ReadOnly = true;
        L.Use("en");
        var said = new HashSet<string>();
        var rig = new Rig("NVIDIA GeForce RTX 3060", 8192, "Sample CPU", 16, 144, 2560, 1440);
        for (int round = 0; round < 60; round++)
        {
            var r = new Random(round);
            var all = new List<SessionRecord>();
            for (int k = 0; k < 60; k++) { int g = r.Next(3); all.Add(Record(r, k, new[] { "racer", "trader", "Minecraft" }[g], new[] { "Racer", "Trader", "Block World" }[g])); }
            if (round % 3 == 0) foreach (var x in all) (x.Limit, x.Kind) = (new[] { "GPU", "CPU", "Cap" }[round / 3 % 3], "session"); // a clear picture
            if (round % 4 == 1) foreach (var x in all) (x.StutterCause, x.StutterLift, x.StutterShare, x.Stutters) = (all[0].StutterCause, all[0].StutterLift, 60, 80);
            if (round % 5 == 2) foreach (var x in all) (x.Avg, x.Low1, x.MaxGpuTemp) = x.Start < all[30].Start ? (100, 60, 70) : (150, 90, 84);
            History.Remove(History.All().ToList());
            History.All().AddRange(all);
            Learner.StudyNow(all);
            Collect(Learner.Lessons(all), said);
            foreach (string game in new[] { "racer", "Minecraft" }) Collect(Learner.Preflight(game, game == "racer" ? "Racer" : "Block World"), said);
            foreach (var x in all)
            {
                Collect(SessionReport.Explain(x), said); Collect(Advisor.Debrief(x, null), said);
                Collect(Advisor.Debrief(x, new Baseline(9, 100, 60, 80, 75) { Lo = 90, Hi = 110 }), said); Collect(Learner.Compare(x), said);
            }
            for (int k = 1; k < all.Count; k += 7) Collect(CompareForm.Rows(all[k - 1], all[k]), said);
            var notes = new[] { 12, 30, 45 }.Select(d => new Change { Text = "Shadows down", Exe = d == 30 ? "" : "racer", Game = d == 30 ? "" : "Racer", At = all[d].Start.AddMinutes(-5) }).ToList();
            var found = Changes.FoundIn(all);
            foreach (var c in notes.Concat(found)) Collect(Changes.Judge(c, all, notes.Concat(found).ToList()), said);
            Collect(Upgrades.For(all, rig with { VramMB = round % 2 == 0 ? 8192 : 4096 }, _ => "Automatic"), said);
            Play(r, said);
        }
        foreach (bool answered in new[] { true, false })
            foreach (int way in new[] { 0, 1, 2 })
                foreach (bool connected in new[] { true, false })
                    foreach (var (avg, jitter, loss, router) in new[] { (30f, 3f, 0f, 1f), (160f, 5f, 0f, 1f), (30f, 60f, 0f, 90f), (30f, 5f, 20f, 1f), (float.NaN, 0f, 100f, 1f), (float.NaN, 0f, 100f, float.NaN), (170f, 80f, 15f, 120f) })
                        using (var n = new NetProbe()) Collect(n.Judge(avg, jitter, loss, router, float.IsNaN(router) ? 100 : 0, way, answered, connected), said);
        Collect(Problems.Snapshot(), said);
        Fixed(said, rig);

        int bad = 0;
        L.Use("de");
        foreach (var (from, to) in new[] { ("3 of 5", "3 von 5"), ("Call of Duty", "Call of Duty"), ("2.  Restart the PC, then NotchHUD.", "2.  Starten") })
            if (!L.T(from).StartsWith(to)) { bad++; Console.WriteLine($"FAIL '{from}' became '{L.T(from)}'"); }
        var time = System.Diagnostics.Stopwatch.StartNew();
        foreach (string code in new[] { "tr", "de", "es" })
        {
            L.Use(code);
            if (a.FirstOrDefault(x => x.EndsWith(".txt")) is { } file) File.WriteAllLines(Path.ChangeExtension(file, code + ".txt"), said.Order(StringComparer.Ordinal).Select(s => s.Replace("\n", "|") + " => " + L.T(s).Replace("\n", "|"))); // to compare two versions
            var left = said.Select(s => (s, t: L.T(s))).Select(x => (x.s, x.t, l: Left(x.s, x.t, code))).Where(x => x.l.Length > 0).ToList();
            // One line for each piece that stayed English, wherever it was.
            foreach (var x in left.SelectMany(x => Regex.Split(x.t, @"(?<=[.:]) | · |[()\n]").Where(p => Left(x.s, p, code).Length > 0).Select(p => (p, x.s))).GroupBy(x => Regex.Replace(x.p, @"[\d.½]+", "#")).OrderByDescending(g => g.Count()).Take(a.Contains("all") ? 400 : 15))
                Console.WriteLine($"FAIL {code} {x.Count(),5}× {x.First().p}   in: {x.First().s}");
            bad += left.Count;
            // The page that is saved: all of it but the list of drivers.
            if (a.FirstOrDefault(x => x.EndsWith(".html")) is { } save) File.WriteAllText(Path.ChangeExtension(save, code + ".html"), _check!.ToHtml());
            // What stands around the findings is the same on every PC. The findings name its parts, so they are only listed.
            string html = _check!.ToHtml();
            foreach (Match m in Regex.Matches(html, @"<(title|h1|h2|b|summary|footer|span)\b[^>]*>([^<]+)<|class=""sub"">([^<]+)<"))
                if (Left(m.Value, System.Net.WebUtility.HtmlDecode(m.Groups[2].Value + m.Groups[3].Value), code) is { Length: > 0 } words) { bad++; Console.WriteLine($"FAIL {code} page of the PC check [{words}]: {m.Value}"); }
            foreach (var f in _check.Findings)
                foreach (string t in new[] { f.Title, f.Detail, f.Fix, f.LinkText })
                    if (Left(t, L.T(t), code).Length > 0) Console.WriteLine($"     {code} a name, or a gap: {L.T(t)}");
        }
        L.Use("en");
        double each = time.Elapsed.TotalMilliseconds / (3 * said.Count);
        Console.WriteLine($"{each:0.000} ms to translate one");
        Console.WriteLine($"{said.Count} sentences in three languages, {bad} with English left over, {(bad == 0 ? 3 * said.Count : 3 * said.Count - bad)} passed, {bad} failed");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>The guide, what Windows' own codes mean, advice for every game on the list, and a check of this PC.</summary>
    static void Fixed(HashSet<string> said, Rig rig)
    {
        Collect(Guide.All, said);
        Collect(NotchWindow.Greeting(new Config()), said);
        string[] codes = { "c0000006", "c0000017", "c000007b", "c0000005", "c0000409", "c000001d", "c0000374", "e0434352", "80000003", "c0000135", "c0000142", "c00000fd", "40000015", "887a0005", "887a0006", "12345678", "" };
        string[] modules = { "nvwgf2umx.dll", "amdxx64.dll", "atidxx64.dll", "igd10iumd64.dll", "ntdll.dll", "KERNELBASE.dll", "RTSSHooks64.dll", "GameOverlayRenderer64.dll", "DiscordHook64.dll", "racer.exe", "UnityPlayer.dll", "jvm.dll", "d3d12.dll", "vulkan-1.dll", "mod.dll_unloaded", "unknown", "" };
        foreach (string code in codes) foreach (string module in modules) Collect(Explain.Crash("racer.exe", code, module), said);
        foreach (uint stop in new uint[] { 0, 0x0A, 0x1A, 0x1E, 0x3B, 0x50, 0x7E, 0x7F, 0x9F, 0xA0, 0xC2, 0xC5, 0xD1, 0xEF, 0xF4, 0x101, 0x109, 0x116, 0x117, 0x119, 0x124, 0x133, 0x139, 0x13A, 0x154, 0x1000007E, 0xDEAD }) Collect(Explain.Stop(stop), said);
        foreach (string code in new[] { "141", "117", "1a1", "1a8", "193", "144", "", "zz" }) foreach (string cat in new[] { "", "0", "LiveKernelEvent" }) Collect(Explain.Hang(code, cat), said);
        foreach (Exception ex in new Exception[] { new UnauthorizedAccessException("x"), new IOException("x", unchecked((int)0x80070070)), new IOException("x", unchecked((int)0x80070020)), new DirectoryNotFoundException("x"), new PathTooLongException("x"), new InvalidOperationException("x"), new System.Net.Http.HttpRequestException("x"), new System.Net.Http.HttpRequestException("x", null, System.Net.HttpStatusCode.Forbidden), new System.Net.Http.HttpRequestException("x", null, System.Net.HttpStatusCode.NotFound), new System.Net.Http.HttpRequestException("x", null, System.Net.HttpStatusCode.InternalServerError), new TaskCanceledException("x") })
        { Collect(Explain.File(ex), said); Collect(Explain.Download(ex), said); Collect(Explain.Tracing(ex), said); }
        Collect(Explain.Tracing(null), said);
        Collect(Explain.CutShort(DateTime.Now, Array.Empty<Explain.LogEntry>(), ""), said);
        // every game on the list, never played and played well or badly
        foreach (var info in GameList.Current.Games)
            foreach (string gpu in new[] { "NVIDIA GeForce GTX 1060", "NVIDIA GeForce RTX 5090", "Radeon RX 570 Series", "Some Card" })
                foreach (float fps in new[] { 0f, 35, 80, 300 })
                {
                    string exe = info.Exe.FirstOrDefault() ?? "x";
                    var r = rig with { Gpu = gpu };
                    var played = fps == 0 ? new() : Enumerable.Range(0, 3).Select(k => new SessionRecord { Game = "Racer", Exe = exe, Start = DateTime.Now.AddDays(k - 5), Seconds = 3000, Avg = fps, Low1 = fps * .6f, Limit = k > 0 && fps > 200 ? "CPU" : "GPU", AvgGpuLoad = 96, PeakVramMB = 8100, VramTotalMB = 8192, Cpu = r.Cpu, Gpu = gpu, Smoothness = 60 }).ToList();
                    foreach (string goal in new[] { "Looks", "FPS" }) Collect(GameAdvisor.For(new FoundGame { Name = "Racer", Key = exe, Info = info, Installed = true }, null, r, played, goal), said);
                }
        said.RemoveWhere(s => Regex.IsMatch(s, "^(Minimum|Recommended) (graphics|processor|memory)")); // the publisher's own words
        var report = _check = SanityCheck.Run(null, false, x => said.Add(x));
        Console.WriteLine($"check of this PC: {report.Findings.Count} findings, {report.Skipped.Count} skipped");
    }

    /// <summary>A few minutes of play in which everything goes wrong at some time: what the notch says about it.</summary>
    static void Play(Random r, HashSet<string> said)
    {
        using var m = new Sensors { VramTotalMB = 8192, RamTotalGB = 32, JavaAbout = "21 G1 8" };
        m.Cpu = Hardware.Cpu("AMD Ryzen 7 9800X3D", float.NaN);
        var ad = new Advisor(); ad.Reset();
        ad.Know = Learner.For("racer", "Racer"); ad.Base = ad.Know.Base;
        var h = new Hist();
        int spikes = 0; double shader = 0;
        float V(params float[] x) => x[r.Next(x.Length)];
        for (int i = 0; i < 700; i++)
        {
            if (i % 40 == 0)
            {
                (m.CpuTemp, m.GpuTemp, m.CpuLoad, m.GpuLoad, m.CpuMaxThread) = (V(60, 88, 96), V(60, 84, 95), V(20, 60, 98), V(40, 75, 99), V(50, 99));
                (m.VramUsedMB, m.RamUsedGB, m.HogName, m.HogPct) = (V(3000, 7500, 8150), V(12, 28, 31), "cloudsync", V(0, 6, 30)); m.OtherDiskName = "cloudsync";
                (m.DiskReadMBs, m.OtherDiskMBs, m.JavaPauseMs, m.DriverPct) = (V(0, 3, 40), V(0, 90), (int)V(0, 40), (int)V(0, 45));
                (m.CpuThrottle, m.GpuThrottle) = (new[] { "", "", "thermal", "power" }[r.Next(4)], new[] { "", "", "thermal", "power" }[r.Next(4)]);
            }
            if (i % 5 == 0) { m.GpuTemp += .4f; m.VramUsedMB += 10; }
            bool stutter = r.NextDouble() < .1;
            if (stutter) { spikes++; shader += V(0, 60); }
            float fps = V(100, 100, 100, 55);
            h.Add(1000 / fps, stutter ? 1 : 0); for (int k = 0; k < 60; k++) h.Add(10, 0);
            var st = new FrameStats { Current = fps, Average = 100, Low1 = V(40, 80), Low01 = 30, FramesLastSec = 100, Samples = 9000, MedianMs = 10, P5Fps = 70, Jitter = V(.02f, .3f), Phase = i % 200 > 180 ? new[] { "loading", "cutscene", "menu" }[r.Next(3)] : "", PhaseSec = i % 200 - 180, PhaseFps = 30,
                SpikeSeq = spikes, Stutters10s = (int)V(0, 1, 5), SpikePeriodMs = i % 300 > 250 ? 5000 : 0, ShaderMs = shader, FreezeSeq = i / 150, LastFreezeMs = 2500 };
            if (ad.Update(st, m, i * 1000L + 60000, h) is { } alert) { Collect(alert, said); said.Add($"4:12  {alert.Title} · {alert.Detail}"); }
            if (i % 20 == 0) Collect(ad.Insights, said);
        }
    }
}
